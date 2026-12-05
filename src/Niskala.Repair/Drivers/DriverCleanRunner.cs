using System.Globalization;
using Microsoft.Extensions.Logging;
using Niskala.Core.Models;
using Niskala.Guardian.Journal;
using Niskala.Interop.Devices;
using Niskala.Scanner.Leftovers;

namespace Niskala.Repair.Drivers;

public enum DriverStep
{
    RestorePoint,
    Processes,
    Programs,
    StorePackages,
    Devices,
    Packages,
    Monitors,
    Leftovers,
    Caches,
    PowerAction,
}

public enum StepOutcome
{
    Started,
    Done,
    Skipped,
    Failed,
}

public sealed record DriverLogEntry(DriverStep Step, StepOutcome Outcome, string Subject, string? Detail = null);

public sealed record DriverCleanResult(IReadOnlyList<DriverLogEntry> Entries, bool NeedsReboot, IReadOnlyList<string> Transactions)
{
    public int Failures => Entries.Count(e => e.Outcome == StepOutcome.Failed);
}

public interface IDriverCleanActions
{
    Task<RestorePointRecord> CreateRestorePointAsync(string description, CancellationToken cancellationToken);

    int StopProcesses(IReadOnlyList<string> names);

    Task<int> RunAsync(string program, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken);

    Task<bool> RemoveStorePackageAsync(string packageFullName, CancellationToken cancellationToken);

    Task<TransactionRecord> CleanAsync(string subjectId, string subjectName, IReadOnlyList<LeftoverItem> items, bool permanent, CancellationToken cancellationToken);
}

public sealed class DriverCleanRunner(IDisplaySystem system, IDriverCleanActions actions, string system32, ILogger logger)
{
    public const string SubjectPrefix = "display-driver.";
    public const int RestartDelaySeconds = 15;

    private const int MsiSuccess = 0;
    private const int MsiRebootRequired = 3010;
    private const int MsiUnknownProduct = 1605;
    private static readonly TimeSpan ProgramTimeout = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan PowerTimeout = TimeSpan.FromSeconds(30);

    public static IReadOnlyList<string> MsiArguments(Guid productCode) =>
        ["/x", productCode.ToString("B", CultureInfo.InvariantCulture), "/qn", "/norestart"];

    public static IReadOnlyList<string> PowerArguments(CleanMode mode) => mode switch
    {
        CleanMode.CleanAndShutdown => ["/s", "/t", RestartDelaySeconds.ToString(CultureInfo.InvariantCulture)],
        _ => ["/r", "/t", RestartDelaySeconds.ToString(CultureInfo.InvariantCulture)],
    };

    public static IEnumerable<PlannedPackage> RemovalOrder(IEnumerable<PlannedPackage> packages) =>
        packages.OrderBy(p => p.Role == PackageRole.Display ? 1 : 0).ThenBy(p => p.Package.PublishedName, StringComparer.OrdinalIgnoreCase);

    public async Task<DriverCleanResult> RunAsync(
        DriverCleanPlan plan, DriverCleanOptions options, IProgress<DriverLogEntry>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(options);
        var entries = new List<DriverLogEntry>();
        var transactions = new List<string>();
        bool reboot = false;
        string subject = SubjectPrefix + string.Join('+', plan.Vendors).ToLowerInvariant();
        string subjectName = string.Join(", ", plan.Vendors);

        void Report(DriverLogEntry entry)
        {
            entries.Add(entry);
            progress?.Report(entry);
            DriverLog.Step(logger, entry.Step, entry.Outcome, entry.Subject, entry.Detail);
        }

        if (plan.RemovesDrivers)
        {
            if (options.CreateRestorePoint)
            {
                Report(new DriverLogEntry(DriverStep.RestorePoint, StepOutcome.Started, subjectName));
                RestorePointRecord point = await actions.CreateRestorePointAsync($"Niskala: display driver cleanup ({subjectName})", cancellationToken).ConfigureAwait(false);
                Report(new DriverLogEntry(DriverStep.RestorePoint, point.Created ? StepOutcome.Done : StepOutcome.Skipped, point.Description, point.Note));
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (plan.Processes.Count > 0)
            {
                int stopped = actions.StopProcesses(plan.Processes);
                Report(new DriverLogEntry(DriverStep.Processes, StepOutcome.Done, stopped.ToString(CultureInfo.InvariantCulture)));
            }

            foreach (InstalledApp program in plan.Programs)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string name = program.DisplayName ?? program.Id;
                Report(new DriverLogEntry(DriverStep.Programs, StepOutcome.Started, name));
                int code = await actions.RunAsync(MsiExec, MsiArguments(program.MsiProductCode!.Value), ProgramTimeout, cancellationToken).ConfigureAwait(false);
                reboot |= code == MsiRebootRequired;
                Report(new DriverLogEntry(DriverStep.Programs, code is MsiSuccess or MsiRebootRequired or MsiUnknownProduct ? StepOutcome.Done : StepOutcome.Failed, name, Code(code)));
            }

            foreach (InstalledApp package in plan.StorePackages)
            {
                cancellationToken.ThrowIfCancellationRequested();
                bool removed = await actions.RemoveStorePackageAsync(package.Package!.FullName, cancellationToken).ConfigureAwait(false);
                Report(new DriverLogEntry(DriverStep.StorePackages, removed ? StepOutcome.Done : StepOutcome.Failed, package.DisplayName ?? package.Package.FamilyName));
            }

            foreach (DisplayAdapter adapter in plan.Adapters)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int error = system.RemoveDevice(DeviceSetupNative.DisplayClass, adapter.InstanceId, out bool needs);
                reboot |= needs;
                Report(Outcome(DriverStep.Devices, adapter.Name, error));
            }

            foreach (PlannedPackage package in RemovalOrder(plan.Packages))
            {
                cancellationToken.ThrowIfCancellationRequested();
                int error = system.UninstallDriverPackage(package.Package.Path, out bool needs);
                reboot |= needs;
                Report(Outcome(DriverStep.Packages, $"{package.Package.PublishedName} ({package.Package.Provider}, {package.Role})", error));
            }

            foreach (DeviceRecord monitor in plan.Monitors)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int error = system.RemoveDevice(DeviceSetupNative.MonitorClass, monitor.InstanceId, out bool needs);
                reboot |= needs;
                Report(Outcome(DriverStep.Monitors, monitor.Description ?? monitor.InstanceId, error));
            }

            if (plan.Leftovers.Count > 0)
            {
                TransactionRecord record = await actions.CleanAsync(subject, subjectName, plan.Leftovers, permanent: false, cancellationToken).ConfigureAwait(false);
                transactions.Add(record.Id);
                Report(Summary(DriverStep.Leftovers, record));
            }
        }

        if (plan.Caches.Count > 0)
        {
            TransactionRecord record = await actions.CleanAsync(subject + ".cache", subjectName, plan.Caches, permanent: true, cancellationToken).ConfigureAwait(false);
            transactions.Add(record.Id);
            Report(Summary(DriverStep.Caches, record));
        }

        if (plan.EndsWithPowerAction)
        {
            int code = await actions.RunAsync(Path.Combine(system32, "shutdown.exe"), PowerArguments(plan.Mode), PowerTimeout, cancellationToken).ConfigureAwait(false);
            Report(new DriverLogEntry(DriverStep.PowerAction, code == 0 ? StepOutcome.Done : StepOutcome.Failed, plan.Mode.ToString(), Code(code)));
        }

        return new DriverCleanResult(entries, reboot, transactions);
    }

    private string MsiExec => Path.Combine(system32, "msiexec.exe");

    private static DriverLogEntry Outcome(DriverStep step, string subject, int error) => error switch
    {
        DeviceSetupNative.ErrorSuccess => new DriverLogEntry(step, StepOutcome.Done, subject),
        DeviceSetupNative.ErrorNotFound => new DriverLogEntry(step, StepOutcome.Skipped, subject, Code(error)),
        _ => new DriverLogEntry(step, StepOutcome.Failed, subject, Code(error)),
    };

    private static DriverLogEntry Summary(DriverStep step, TransactionRecord record)
    {
        int removed = record.Items.Count(i => i.Status is RemovalStatus.Removed or RemovalStatus.ScheduledAtReboot);
        int failed = record.Items.Count(i => i.Status == RemovalStatus.Failed);
        string counts = string.Create(CultureInfo.InvariantCulture, $"{removed}/{record.Items.Count}");
        return new DriverLogEntry(step, failed == 0 ? StepOutcome.Done : StepOutcome.Failed, counts, record.Id);
    }

    private static string Code(int code) => string.Create(CultureInfo.InvariantCulture, $"code {code}");
}

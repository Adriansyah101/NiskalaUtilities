using System.ComponentModel;
using System.Diagnostics;
using Niskala.Core.Models;
using Niskala.Guardian.Cleanup;
using Niskala.Guardian.Journal;
using Niskala.Guardian.RestorePoints;
using Niskala.Repair.Drivers;
using Niskala.Scanner.Fingerprints;
using Niskala.Scanner.Leftovers;
using Niskala.Uninstall.Packages;

namespace Niskala.Host;

public sealed class DisplayDriverActions(IRestorePointService restorePoints, LeftoverCleaner cleaner, IPackageRemover packages, TimeProvider? time = null)
    : IDriverCleanActions
{
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(5);
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public Task<RestorePointRecord> CreateRestorePointAsync(string description, CancellationToken cancellationToken) =>
        restorePoints.CreateAsync(description, cancellationToken);

    public int StopProcesses(IReadOnlyList<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        int stopped = 0;
        foreach (string name in names)
        {
            foreach (Process process in Process.GetProcessesByName(name))
            {
                using (process)
                {
                    try
                    {
                        process.Kill();
                        process.WaitForExit(StopWait);
                        stopped++;
                    }
                    catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
                    {
                        continue;
                    }
                }
            }
        }

        return stopped;
    }

    public Task<int> RunAsync(string program, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken) =>
        ProcessRun.RunAsync(program, arguments, timeout, cancellationToken);

    public async Task<bool> RemoveStorePackageAsync(string packageFullName, CancellationToken cancellationToken) =>
        (await packages.RemoveAsync(packageFullName, cancellationToken).ConfigureAwait(false)).Succeeded;

    public async Task<TransactionRecord> CleanAsync(
        string subjectId, string subjectName, IReadOnlyList<LeftoverItem> items, bool permanent, CancellationToken cancellationToken)
    {
        var app = new InstalledApp { Id = subjectId, Sources = AppSources.None, Scope = InstallScope.Machine, DisplayName = subjectName };
        var fingerprint = new Fingerprint { AppId = subjectId, TakenAt = _time.GetUtcNow() };
        var options = new CleanOptions { Kind = TransactionKind.DriverClean, Permanent = permanent, CreateRestorePoint = false };
        CleanResult result = await cleaner.CleanAsync(app, fingerprint, items, options, cancellationToken: cancellationToken).ConfigureAwait(false);
        return result.Transaction;
    }
}

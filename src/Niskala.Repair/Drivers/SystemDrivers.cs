using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using Niskala.Interop.Devices;

namespace Niskala.Repair.Drivers;

public sealed class SystemDisplay : IDisplaySystem, IDriverFileSystem
{
    private const string ClassKey = @"SYSTEM\CurrentControlSet\Control\Class\";
    private const string BiosValue = "HardwareInformation.BiosString";

    public static SystemDisplay Instance { get; } = new();

    public static SystemSummary Summary()
    {
        using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey? version = machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        int build = int.TryParse(version?.GetValue("CurrentBuild") as string, out int parsed) ? parsed : Environment.OSVersion.Version.Build;
        return DisplayAdapterScanner.Summarize(Instance, build, version?.GetValue("DisplayVersion") as string);
    }

    public BootMode BootMode => DeviceSetupNative.CurrentBootMode();

    public IReadOnlyList<DeviceRecord> Devices(Guid classGuid, bool presentOnly) => DeviceSetupNative.List(classGuid, presentOnly);

    public DriverKeyValues? DriverValues(string driverKey)
    {
        try
        {
            using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using RegistryKey? key = machine.OpenSubKey(ClassKey + driverKey);
            if (key is null)
            {
                return null;
            }

            return new DriverKeyValues(
                key.GetValue("DriverDesc") as string,
                key.GetValue("DriverVersion") as string,
                key.GetValue("InfPath") as string,
                key.GetValue("InfSection") as string,
                key.GetValue("ProviderName") as string,
                key.GetValue("MatchingDeviceId") as string,
                DisplayAdapterScanner.DecodeBios(key.GetValue(BiosValue)));
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    public int RemoveDevice(Guid classGuid, string instanceId, out bool needsReboot) =>
        DeviceSetupNative.TryRemoveDevice(classGuid, instanceId, out needsReboot);

    public int UninstallDriverPackage(string infPath, out bool needsReboot) =>
        DeviceSetupNative.TryUninstallDriverPackage(infPath, out needsReboot);

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public IReadOnlyList<string> Directories(string path)
    {
        try
        {
            return Directory.Exists(path) ? Directory.GetDirectories(path) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public bool KeyExists(string path) => Open(path, key => true);

    public IReadOnlyList<string> SubKeys(string path) => Open(path, key => (IReadOnlyList<string>)key.GetSubKeyNames()) ?? [];

    private static T? Open<T>(string path, Func<RegistryKey, T> read)
    {
        int slash = path.IndexOf('\\');
        if (slash < 0)
        {
            return default;
        }

        RegistryHive? hive = path[..slash].ToUpperInvariant() switch
        {
            "HKLM" or "HKEY_LOCAL_MACHINE" => RegistryHive.LocalMachine,
            "HKCU" or "HKEY_CURRENT_USER" => RegistryHive.CurrentUser,
            _ => null,
        };
        if (hive is null)
        {
            return default;
        }

        try
        {
            using RegistryKey root = RegistryKey.OpenBaseKey(hive.Value, RegistryView.Registry64);
            using RegistryKey? key = root.OpenSubKey(path[(slash + 1)..]);
            return key is null ? default : read(key);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return default;
        }
    }
}

public sealed class SystemSafeBootPlatform(string system32, string markerPath) : ISafeBootPlatform
{
    private const string RunOnceKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce";
    private static readonly TimeSpan BcdTimeout = TimeSpan.FromSeconds(30);

    public static string DefaultMarkerPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Niskala", SafeModeBoot.MarkerFileName);

    public bool MarkerExists => File.Exists(markerPath);

    public Task<int> RunBcdEditAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken) =>
        ProcessRun.RunAsync(Path.Combine(system32, "bcdedit.exe"), arguments, BcdTimeout, cancellationToken);

    public void SetRunOnce(string name, string? command)
    {
        using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey key = machine.CreateSubKey(RunOnceKey, writable: true);
        if (command is null)
        {
            key.DeleteValue(name, throwOnMissingValue: false);
        }
        else
        {
            key.SetValue(name, command, RegistryValueKind.String);
        }
    }

    public bool RunOnceExists(string name)
    {
        using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey? key = machine.OpenSubKey(RunOnceKey);
        return key?.GetValue(name) is not null;
    }

    public void WriteMarker()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(markerPath)!);
        File.WriteAllText(markerPath, DateTimeOffset.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
    }

    public void DeleteMarker() => File.Delete(markerPath);
}

public static class ProcessRun
{
    public const int TimedOut = -1;
    public const int NotStarted = -2;

    public static async Task<int> RunAsync(string program, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(program);
        ArgumentNullException.ThrowIfNull(arguments);
        var start = new ProcessStartInfo(program) { UseShellExecute = false, CreateNoWindow = true };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process? process = StartOrNull(start);
        if (process is null)
        {
            return NotStarted;
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            return process.ExitCode;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            process.Kill(entireProcessTree: true);
            return TimedOut;
        }
    }

    private static Process? StartOrNull(ProcessStartInfo start)
    {
        try
        {
            return Process.Start(start);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}

internal static partial class DriverLog
{
    [LoggerMessage(EventId = 6101, Level = LogLevel.Information, Message = "Display driver step {Step} {Outcome}: {Subject} {Detail}")]
    public static partial void Step(ILogger logger, DriverStep step, StepOutcome outcome, string subject, string? detail);

    [LoggerMessage(EventId = 6102, Level = LogLevel.Warning, Message = "Display driver options at {Path} could not be used: {Error}")]
    public static partial void OptionsFailed(ILogger logger, string path, string error);

    [LoggerMessage(EventId = 6103, Level = LogLevel.Information, Message = "Safe Mode boot armed once (network {Network})")]
    public static partial void SafeBootArmed(ILogger logger, bool network);

    [LoggerMessage(EventId = 6104, Level = LogLevel.Error, Message = "Safe Mode boot could not be armed: bcdedit exit code {Code}")]
    public static partial void SafeBootFailed(ILogger logger, int code);

    [LoggerMessage(EventId = 6105, Level = LogLevel.Information, Message = "Safe Mode boot value removed: bcdedit exit code {Code}")]
    public static partial void SafeBootRestored(ILogger logger, int code);
}

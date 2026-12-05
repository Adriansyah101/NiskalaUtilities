using Microsoft.Extensions.Logging;

namespace Niskala.Repair.Drivers;

public interface ISafeBootPlatform
{
    Task<int> RunBcdEditAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken);

    void SetRunOnce(string name, string? command);

    bool RunOnceExists(string name);

    bool MarkerExists { get; }

    void WriteMarker();

    void DeleteMarker();
}

public enum SafeBootResult
{
    Armed,
    Restored,
    NothingToDo,
    Failed,
}

public sealed class SafeModeBoot(ISafeBootPlatform platform, string system32, ILogger logger, string? launcher = null)
{
    public const string RunOnceName = "*NiskalaSafeBootReturn";
    public const string LaunchName = "*NiskalaSafeMode";
    public const string LaunchSwitch = "--display-driver-cleaner";
    public const string MarkerFileName = "safe-boot.marker";

    public static IReadOnlyList<string> EnterArguments(bool network) =>
        ["/set", "{current}", "safeboot", network ? "network" : "minimal"];

    public static IReadOnlyList<string> LeaveArguments { get; } = ["/deletevalue", "{current}", "safeboot"];

    public string ReturnCommand => $"\"{Path.Combine(system32, "bcdedit.exe")}\" {string.Join(' ', LeaveArguments)}";

    public string? LaunchCommand => string.IsNullOrWhiteSpace(launcher) ? null : $"\"{launcher}\" {LaunchSwitch}";

    public static bool WantsDisplayDrivers(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return args.Any(a => string.Equals(a.Trim(), LaunchSwitch, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<SafeBootResult> ArmAsync(bool network, CancellationToken cancellationToken = default)
    {
        platform.WriteMarker();
        platform.SetRunOnce(RunOnceName, ReturnCommand);
        if (LaunchCommand is { } launch)
        {
            platform.SetRunOnce(LaunchName, launch);
        }

        int code = await platform.RunBcdEditAsync(EnterArguments(network), cancellationToken).ConfigureAwait(false);
        if (code == 0)
        {
            DriverLog.SafeBootArmed(logger, network);
            return SafeBootResult.Armed;
        }

        platform.SetRunOnce(RunOnceName, null);
        platform.SetRunOnce(LaunchName, null);
        platform.DeleteMarker();
        DriverLog.SafeBootFailed(logger, code);
        return SafeBootResult.Failed;
    }

    public async Task<SafeBootResult> RestoreAsync(CancellationToken cancellationToken = default)
    {
        if (!platform.MarkerExists)
        {
            return SafeBootResult.NothingToDo;
        }

        int code = await platform.RunBcdEditAsync(LeaveArguments, cancellationToken).ConfigureAwait(false);
        platform.DeleteMarker();
        DriverLog.SafeBootRestored(logger, code);
        if (code == 0)
        {
            platform.SetRunOnce(RunOnceName, null);
            return SafeBootResult.Restored;
        }

        return platform.RunOnceExists(RunOnceName) ? SafeBootResult.Failed : SafeBootResult.Restored;
    }

    public bool ForgetLaunch(bool safeMode)
    {
        if (safeMode || !platform.RunOnceExists(LaunchName))
        {
            return false;
        }

        platform.SetRunOnce(LaunchName, null);
        return true;
    }
}

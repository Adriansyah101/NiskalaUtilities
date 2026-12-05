using Microsoft.Windows.AppLifecycle;
using Niskala.Repair.Drivers;
using Niskala.Tracker.Launching;

namespace Niskala.UI.Services;

internal static class LaunchRouting
{
    private const string InstanceKey = "Niskala.Main";

    public static string? StartupInstaller { get; private set; }

    public static bool StartupDisplayDrivers { get; private set; }

    public static string LauncherExecutable =>
        ExplorerTrackVerb.PreferredExecutable(Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Niskala.exe"), File.Exists);

    public static event Action<string>? InstallerForwarded;

    public static event Action? DisplayDriversForwarded;

    public static bool ForwardOrRegister(string[] args)
    {
        StartupInstaller = TrackArguments.InstallerFrom(args);
        StartupDisplayDrivers = SafeModeBoot.WantsDisplayDrivers(args);
        AppInstance key;
        try
        {
            key = AppInstance.FindOrRegisterForKey(InstanceKey);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            return false;
        }

        if (key.IsCurrent)
        {
            key.Activated += OnActivated;
            return false;
        }

        if (StartupInstaller is null && !StartupDisplayDrivers)
        {
            return false;
        }

        try
        {
            AppActivationArguments activation = AppInstance.GetCurrent().GetActivatedEventArgs();
            Task.Run(() => key.RedirectActivationToAsync(activation).AsTask()).Wait();
            return true;
        }
        catch (Exception ex) when (ex is AggregateException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            return false;
        }
    }

    private static void OnActivated(object? sender, AppActivationArguments e)
    {
        if (e.Kind != ExtendedActivationKind.Launch || e.Data is not Windows.ApplicationModel.Activation.ILaunchActivatedEventArgs launch)
        {
            return;
        }

        IReadOnlyList<string> args = TrackArguments.Split(launch.Arguments);
        if (TrackArguments.InstallerFrom(args) is { } installer)
        {
            InstallerForwarded?.Invoke(installer);
        }
        else if (SafeModeBoot.WantsDisplayDrivers(args))
        {
            DisplayDriversForwarded?.Invoke();
        }
    }
}

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Niskala.Interop.Devices;
using Niskala.Repair.Drivers;
using Niskala.UI.Services;

namespace Niskala.UI;

public partial class App : Application
{
    private MainWindow? _window;
    private UiServices? _services;

    public App()
    {
        InitializeComponent();
        UiSettings loaded = UiSettings.Load();
        Settings = loaded.Sanitized();
        if (Settings != loaded)
        {
            Settings.Save(NullLogger.Instance);
        }

        Strings.Use(Settings.Indonesian);
        UnhandledException += OnUnhandledException;
    }

    internal UiSettings Settings { get; private set; }

    public ElementTheme Theme => Settings.LightTheme ? ElementTheme.Light : ElementTheme.Dark;

    internal void Update(UiSettings settings)
    {
        Settings = settings;
        settings.Save(_services is { } services ? services.Host.LoggerFactory.CreateLogger<App>() : NullLogger.Instance);
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        _services = new UiServices(DispatcherQueue.GetForCurrentThread());
        bool safeMode = !Settings.SkipSafeModeDrivers && SystemDisplay.Instance.BootMode != BootMode.Normal;
        _services.Navigation.Select(UiSettings.StartPage(Settings.Page, LaunchRouting.StartupDisplayDrivers || safeMode));
        _services.Navigation.Shown += section => Update(Settings with { Page = UiSettings.PageId(section) });
        _window = new MainWindow(this, _services);
        _window.Closed += (_, _) => _services.Dispose();
        await _window.ShowWhenRenderedAsync();
        SplashHandoff.Signal();
        _services.Updates.CheckOnStart();
        LaunchRouting.InstallerForwarded += installer => _services.Dispatcher.TryEnqueue(() =>
        {
            _window.Activate();
            _services.Tracker.TrackFromShell(installer);
        });
        LaunchRouting.DisplayDriversForwarded += () => _services.Dispatcher.TryEnqueue(() =>
        {
            _window.Activate();
            _services.Navigation.Select(Section.DisplayDrivers);
        });
        if (LaunchRouting.StartupInstaller is { } startup)
        {
            _services.Tracker.TrackFromShell(startup);
        }

        if (_services.Tracker.WatchInstallers)
        {
            _services.Tracker.StartInstallerWatch();
        }

        await _services.Settings.ReapplyOnStartAsync();
        await _services.DisplayDrivers.RestoreSafeBootAsync();
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        if (_services is { } services)
        {
            UiLog.Unhandled(services.Host.LoggerFactory.CreateLogger<App>(), e.Exception);
        }
    }
}

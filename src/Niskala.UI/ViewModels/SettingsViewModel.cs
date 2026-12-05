using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Niskala.Core.Diagnostics;
using Niskala.Guardian.Journal;
using Niskala.Host;
using Niskala.Optimizer.Battery;
using Niskala.UI.Services;

namespace Niskala.UI.ViewModels;

public enum SettingsCard
{
    Appearance,
    Battery,
    Updates,
}

public sealed record ChargePanel(
    string Percent,
    double PercentValue,
    string Power,
    string Mode,
    string Note,
    bool HasBattery,
    bool CanControl,
    bool CanChooseLimit,
    bool LimitOn)
{
    public static ChargePanel From(ChargeSnapshot snapshot, ChargeLimitPreference preference, Strings s)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(preference);
        ArgumentNullException.ThrowIfNull(s);
        BatteryStatus battery = snapshot.Battery;
        ChargeCapability capability = battery.Present ? snapshot.Capability : ChargeCapability.Unsupported;
        string note = !battery.Present ? s.BatteryNone
            : capability.Kind switch
            {
                ChargeControlKind.CustomLimit => s.BatteryCustomNote,
                ChargeControlKind.FixedConservation => s.BatteryFixedNote,
                _ => s.BatteryUnsupported,
            };
        return new ChargePanel(
            s.BatteryPercent(battery.Percent),
            battery.Percent ?? 0,
            s.ChargeStateText(battery.State),
            s.ChargeModeText(capability.Kind, capability.IsActive),
            note,
            battery.Present,
            capability.CanControl,
            capability.Kind == ChargeControlKind.CustomLimit,
            capability.CanControl && (capability.IsActive ?? preference.Enabled));
    }

    public string ResumeText(int limit, Strings s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return CanChooseLimit ? s.BatteryResumeBelow(ChargeLimit.ResumeBelow(limit)) : s.BatteryResumeByFirmware;
    }
}

public sealed partial class SettingsViewModel : ObservableObject
{
    public const int DarkIndex = 0;
    public const int LightIndex = 1;
    public const int EnglishIndex = 0;
    public const int IndonesianIndex = 1;

    public static readonly TimeSpan LiveInterval = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan LimitSettle = TimeSpan.FromMilliseconds(450);

    private readonly UiServices _services;
    private readonly Lazy<ChargeLimitService> _charge;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DispatcherQueueTimer? _live;
    private CancellationTokenSource? _settle;
    private ChargeSnapshot? _snapshot;
    private ChargePanel? _panel;
    private SettingsCard? _reveal;
    private bool _quiet;

    internal SettingsViewModel(UiServices services)
    {
        _services = services;
        _charge = new Lazy<ChargeLimitService>(services.Host.CreateChargeLimitService);
        services.Navigation.PropertyChanged += OnNavigationChanged;
        StopText = S.BatteryStopAt(ChargeLimit.Default);
        ResumeText = S.BatteryResumeByFirmware;
    }

    public event Action? RevealRequested;

    public event Action? TabShown;

    public Strings S => Strings.Current;

    public UpdatesViewModel Updates => _services.Updates;

    public TrackerViewModel Tracker => _services.Tracker;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TabIndex), nameof(IsGeneralTab), nameof(IsPowerTab), nameof(IsIntegrationsTab), nameof(IsUpdatesTab))]
    public partial SettingsTab Tab { get; set; } = SettingsTabs.Parse(AppPrefs.Current.SettingsTab);

    public int TabIndex
    {
        get => SettingsTabs.Index(Tab);
        set => Tab = SettingsTabs.At(value);
    }

    public bool IsGeneralTab => Tab == SettingsTab.General;

    public bool IsPowerTab => Tab == SettingsTab.Power;

    public bool IsIntegrationsTab => Tab == SettingsTab.Integrations;

    public bool IsUpdatesTab => Tab == SettingsTab.Updates;

    public bool OpenDriversInSafeMode
    {
        get => !AppPrefs.Current.SkipSafeModeDrivers;
        set
        {
            AppPrefs.Change(s => s with { SkipSafeModeDrivers = !value });
            OnPropertyChanged();
        }
    }

    public bool RestorePointsByDefault
    {
        get => !AppPrefs.Current.SkipRestorePoints;
        set
        {
            AppPrefs.Change(s => s with { SkipRestorePoints = !value });
            _services.QuickScan.CreateRestorePoint = value;
            _services.SelectiveClean.CreateRestorePoint = value;
            _services.Integrity.CreateRestorePoint = value;
            OnPropertyChanged();
        }
    }

    [ObservableProperty]
    public partial string ExclusionsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string FolderError { get; set; } = string.Empty;

    public static SettingsTab TabOf(SettingsCard card) => card switch
    {
        SettingsCard.Battery => SettingsTab.Power,
        SettingsCard.Updates => SettingsTab.Updates,
        _ => SettingsTab.General,
    };

    public static IReadOnlyList<int> Presets => ChargeLimit.Presets;

    public double MinimumLimit => ChargeLimit.Minimum;

    public double MaximumLimit => ChargeLimit.Maximum;

    public double LimitStep => ChargeLimit.Step;

    public int ThemeIndex
    {
        get => _services.Navigation.IsLightTheme ? LightIndex : DarkIndex;
        set
        {
            if (value is DarkIndex or LightIndex && (value == LightIndex) != _services.Navigation.IsLightTheme)
            {
                _services.Post(_services.ToggleTheme);
            }
        }
    }

    public int LanguageIndex
    {
        get => S.Indonesian ? IndonesianIndex : EnglishIndex;
        set
        {
            if (value is EnglishIndex or IndonesianIndex && (value == IndonesianIndex) != S.Indonesian)
            {
                _services.Post(_services.ToggleLanguage);
            }
        }
    }

    [ObservableProperty]
    public partial bool IsBatteryBusy { get; set; }

    [ObservableProperty]
    public partial string BatteryPercent { get; set; } = Strings.Current.BatteryNoPercent;

    [ObservableProperty]
    public partial double BatteryLevel { get; set; }

    [ObservableProperty]
    public partial string PowerText { get; set; } = Strings.Current.BatteryReading;

    [ObservableProperty]
    public partial string ModeText { get; set; } = Strings.Current.BatteryReading;

    [ObservableProperty]
    public partial string NoteText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasBattery { get; set; }

    [ObservableProperty]
    public partial bool CanControl { get; set; }

    [ObservableProperty]
    public partial bool CanChooseLimit { get; set; }

    [ObservableProperty]
    public partial bool IsLimitOn { get; set; }

    [ObservableProperty]
    public partial double Limit { get; set; } = ChargeLimit.Default;

    [ObservableProperty]
    public partial int PresetIndex { get; set; } = Presets.Count - 1;

    [ObservableProperty]
    public partial string StopText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ResumeText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BatteryResult { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BatteryError { get; set; } = string.Empty;

    public static int PresetIndexOf(int limit) => Math.Max(0, Presets.ToList().IndexOf(ChargeLimit.Snap(limit)));

    public void ShowUpdates()
    {
        Tab = SettingsTab.Updates;
        _services.Navigate(Section.Settings);
    }

    public void RefreshExclusions()
    {
        int count;
        try
        {
            count = NiskalaHost.CreateRegistryExclusions().Load().Count;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            count = 0;
        }

        ExclusionsText = S.IgnoredCount(count);
    }

    [RelayCommand]
    private void OpenLogs() => OpenFolder(JsonLinesFileLoggerProvider.DefaultDirectory);

    [RelayCommand]
    private void OpenBackups() => OpenFolder(TransactionStore.DefaultDirectory);

    [RelayCommand]
    private void ManageExclusions() => _services.Navigate(Section.Registry);

    partial void OnTabChanged(SettingsTab value)
    {
        AppPrefs.Change(s => s with { SettingsTab = SettingsTabs.Id(value) });
        TabShown?.Invoke();
    }

    private void OpenFolder(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            FolderError = ex.Message;
            return;
        }

        int error = ShellLauncher.OpenFolder(folder);
        FolderError = error == 0 ? string.Empty : S.FolderOpenFailed(error);
    }

    public void EnsureLoaded()
    {
        RefreshExclusions();
        if (_snapshot is null)
        {
            _ = RefreshAsync(probe: true);
        }
    }

    public void StartLive()
    {
        if (_live is null)
        {
            _live = _services.Dispatcher.CreateTimer();
            _live.Interval = LiveInterval;
            _live.Tick += (_, _) => _ = RefreshAsync(probe: false);
        }

        _live.Start();
    }

    public void StopLive() => _live?.Stop();

    public void Reveal(SettingsCard card)
    {
        Tab = TabOf(card);
        _reveal = card;
        _services.Navigate(Section.Settings);
        RevealRequested?.Invoke();
    }

    public SettingsCard? TakeReveal()
    {
        SettingsCard? card = _reveal;
        _reveal = null;
        return card;
    }

    public async Task ReapplyOnStartAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(true);
        try
        {
            ChargeLimitService charge = _charge.Value;
            ChargeApplyResult? result = await Task.Run(charge.ReapplySaved).ConfigureAwait(true);
            if (result is { Succeeded: false, Outcome: not ChargeApplyOutcome.NoBattery })
            {
                BatteryError = S.ChargeApplyText(result, enabled: true);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RefreshAsync(bool probe)
    {
        await _gate.WaitAsync().ConfigureAwait(true);
        try
        {
            ChargeLimitService charge = _charge.Value;
            if (probe || _snapshot is null)
            {
                IsBatteryBusy = true;
                _snapshot = await Task.Run(charge.Probe).ConfigureAwait(true);
                Show(_snapshot, await Task.Run(() => charge.Preference).ConfigureAwait(true), settings: true);
            }
            else
            {
                BatteryStatus battery = await Task.Run(charge.ReadBattery).ConfigureAwait(true);
                _snapshot = _snapshot with { Battery = battery.Present || !_snapshot.Battery.Present ? battery : _snapshot.Battery };
                Show(_snapshot, new ChargeLimitPreference { Enabled = IsLimitOn, Limit = ChargeLimit.Snap(Limit) }, settings: false);
            }
        }
        finally
        {
            IsBatteryBusy = false;
            _gate.Release();
        }
    }

    partial void OnIsLimitOnChanged(bool value)
    {
        if (!_quiet)
        {
            _ = ApplyAsync();
        }
    }

    partial void OnLimitChanged(double value)
    {
        int limit = ChargeLimit.Snap(value);
        Quietly(() => PresetIndex = PresetIndexOf(limit));
        StopText = S.BatteryStopAt(limit);
        ResumeText = _panel?.ResumeText(limit, S) ?? S.BatteryResumeByFirmware;
        if (_quiet)
        {
            return;
        }

        if (IsLimitOn && CanChooseLimit)
        {
            _ = SettleThenApplyAsync();
        }
        else
        {
            ChargeLimitService charge = _charge.Value;
            var preference = new ChargeLimitPreference { Enabled = IsLimitOn, Limit = limit };
            _ = Task.Run(() => charge.Remember(preference));
        }
    }

    partial void OnPresetIndexChanged(int value)
    {
        if (!_quiet && value >= 0 && value < Presets.Count)
        {
            Limit = Presets[value];
        }
    }

    private async Task SettleThenApplyAsync()
    {
        TaskViewModel.Stop(_settle);
        _settle?.Dispose();
        var settle = new CancellationTokenSource();
        _settle = settle;
        try
        {
            await Task.Delay(LimitSettle, settle.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await ApplyAsync().ConfigureAwait(true);
    }

    private async Task ApplyAsync()
    {
        var preference = new ChargeLimitPreference { Enabled = IsLimitOn, Limit = ChargeLimit.Snap(Limit) };
        await _gate.WaitAsync().ConfigureAwait(true);
        try
        {
            IsBatteryBusy = true;
            BatteryResult = string.Empty;
            BatteryError = string.Empty;
            ChargeLimitService charge = _charge.Value;
            ChargeApplyResult result = await Task.Run(() => charge.Apply(preference)).ConfigureAwait(true);
            if (result.Succeeded)
            {
                BatteryResult = S.ChargeApplyText(result, preference.Enabled);
            }
            else
            {
                BatteryError = S.ChargeApplyText(result, preference.Enabled);
            }

            _snapshot = await Task.Run(charge.Probe).ConfigureAwait(true);
            Show(_snapshot, preference, settings: result.Succeeded);
        }
        finally
        {
            IsBatteryBusy = false;
            _gate.Release();
        }
    }

    private void Show(ChargeSnapshot snapshot, ChargeLimitPreference preference, bool settings)
    {
        ChargePanel panel = ChargePanel.From(snapshot, preference, S);
        _panel = panel;
        Quietly(() =>
        {
            BatteryPercent = panel.Percent;
            BatteryLevel = panel.PercentValue;
            PowerText = panel.Power;
            ModeText = panel.Mode;
            NoteText = panel.Note;
            HasBattery = panel.HasBattery;
            CanControl = panel.CanControl;
            CanChooseLimit = panel.CanChooseLimit;
            if (settings)
            {
                IsLimitOn = panel.LimitOn;
                Limit = preference.Limit;
            }
            else if (!panel.CanControl)
            {
                IsLimitOn = false;
            }

            int limit = ChargeLimit.Snap(Limit);
            PresetIndex = PresetIndexOf(limit);
            StopText = S.BatteryStopAt(limit);
            ResumeText = panel.ResumeText(limit, S);
        });
    }

    private void Quietly(Action change)
    {
        bool was = _quiet;
        _quiet = true;
        try
        {
            change();
        }
        finally
        {
            _quiet = was;
        }
    }

    private void OnNavigationChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NavigationViewModel.IsLightTheme))
        {
            OnPropertyChanged(nameof(ThemeIndex));
        }
    }
}

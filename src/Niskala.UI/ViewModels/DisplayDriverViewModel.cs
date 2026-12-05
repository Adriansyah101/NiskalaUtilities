using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using Niskala.Core.Models;
using Niskala.Guardian.Journal;
using Niskala.Guardian.Settings;
using Niskala.Interop.Devices;
using Niskala.Repair.Drivers;
using Niskala.UI.Services;

namespace Niskala.UI.ViewModels;

public sealed partial class VendorRow(VendorChoice choice, bool detected) : ObservableObject
{
    public VendorChoice Choice { get; } = choice;

    public BrandBadge Badge { get; } = BrandBadge.ForVendor(choice);

    public string Name => Strings.VendorName(Choice);

    public bool Detected { get; } = detected;

    public string DetectedText => Strings.Current.DriversDetected;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

public sealed partial class DriverOptionRow(DriverOption option, Action<DriverOptionRow> changed) : ObservableObject
{
    public DriverOption Option { get; } = option;

    public string Label => Strings.Current.OptionLabel(Option);

    public string Warning => Strings.Current.OptionWarning(Option);

    public bool HasWarning => Warning.Length > 0;

    public bool IsSub => DriverOptionTable.ParentOf(Option) is not null;

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    [ObservableProperty]
    public partial bool IsEnabled { get; set; } = true;

    partial void OnIsCheckedChanged(bool value) => changed(this);
}

public sealed partial class DisplayDriverViewModel : ObservableObject
{
    private readonly UiServices _services;
    private readonly DriverOptionsStore _store;
    private readonly Dictionary<DriverOption, DriverOptionRow> _rows = [];
    private DriverCleanOptions _options;
    private IReadOnlyList<DisplayAdapter> _adapters = [];
    private bool _syncing;

    internal DisplayDriverViewModel(UiServices services)
    {
        _services = services;
        _store = services.Host.CreateDriverOptionsStore();
        _options = _store.Load();
        foreach (DriverOption option in DriverOptionTable.All)
        {
            var row = new DriverOptionRow(option, OnOptionChanged);
            _rows[option] = row;
            (DriverOptionTable.IsExpert(option) ? ExpertOptions(DriverOptionTable.TabOf(option)) : OptionsOf(DriverOptionTable.TabOf(option))).Add(row);
        }

        SyncRows();
        RebuildVendors();
    }

    public Strings S => Strings.Current;

    public VendorRowCollection Vendors { get; } = [];

    public DriverOptionRowCollection GeneralOptions { get; } = [];

    public DriverOptionRowCollection NvidiaOptions { get; } = [];

    public DriverOptionRowCollection AmdOptions { get; } = [];

    public DriverOptionRowCollection IntelOptions { get; } = [];

    public DriverOptionRowCollection QualcommOptions { get; } = [];

    public DriverOptionRowCollection IntelExpertOptions { get; } = [];

    public DriverOptionRowCollection QualcommExpertOptions { get; } = [];

    public LogLineCollection Lines { get; } = [];

    public StatusBanner Banner { get; } = new();

    public DriverCleanOptions Options => _options;

    [ObservableProperty]
    public partial string SystemText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSafeModeAdvice), nameof(SafeModeStatus))]
    public partial bool IsSafeMode { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSafeModeAdvice))]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(RestartToSafeModeCommand), nameof(RestoreUpdateDefaultsCommand), nameof(ResetOptionsCommand), nameof(DetectCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChoiceName))]
    public partial VendorChoice Choice { get; set; } = VendorChoice.All;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UpdateBlockStatus))]
    public partial bool PreventUpdates { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentOptions), nameof(CurrentExpertOptions), nameof(HasExpertOptions))]
    public partial OptionTab Tab { get; set; }

    public bool IsIdle => !IsBusy;

    public bool ShowSafeModeAdvice => IsLoaded && !IsSafeMode && _options.SafeModePrompt;

    public string SafeModeStatus => IsSafeMode ? Strings.Current.SafeModeRunning : Strings.Current.SafeModeNormal;

    public string RestorePointStatus => Strings.Current.OnOff(_options.CreateRestorePoint);

    public string UpdateBlockStatus => Strings.Current.OnOff(PreventUpdates);

    public string ChoiceName => Strings.VendorName(Choice);

    public DriverOptionRowCollection CurrentOptions => OptionsOf(Tab);

    public DriverOptionRowCollection CurrentExpertOptions => ExpertOptions(Tab);

    public bool HasExpertOptions => CurrentExpertOptions.Count > 0;

    public void EnsureLoaded()
    {
        if (!IsLoaded && !IsBusy)
        {
            _ = DetectAsync();
        }
    }

    public void Select(VendorChoice choice)
    {
        Choice = choice;
        if (_options.RememberLastGpu)
        {
            Save(_options with { LastChoice = choice });
        }
    }

    public async Task RestoreSafeBootAsync()
    {
        SafeModeBoot boot = _services.Host.CreateSafeModeBoot();
        SafeBootResult result = await Task.Run(async () =>
        {
            boot.ForgetLaunch(SystemDisplay.Instance.BootMode != BootMode.Normal);
            return await boot.RestoreAsync();
        });
        if (result == SafeBootResult.Restored)
        {
            Banner.Show(InfoBarSeverity.Success, S.SafeModeRestored);
        }
    }

    public async Task RunAsync(CleanMode mode)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        Banner.Show(InfoBarSeverity.Informational, S.DriversWorking);
        try
        {
            if (mode != CleanMode.ShaderCacheOnly && _services.Apps.Inventory.Count == 0)
            {
                await _services.Apps.LoadAsync();
            }

            IReadOnlyList<InstalledApp> apps = _services.Apps.Inventory;
            DriverCleanOptions options = _options;
            VendorChoice choice = Choice;
            bool safe = IsSafeMode;
            DriverCleanPlan plan = await Task.Run(() =>
            {
                SystemDisplay display = SystemDisplay.Instance;
                bool full = mode != CleanMode.ShaderCacheOnly;
                DriverPaths paths = DriverPaths.ForCurrentMachine();
                var input = new DriverCleanInput(
                    mode,
                    choice,
                    options,
                    full ? DisplayAdapterScanner.Scan(display) : [],
                    full && options.RemoveMonitors ? display.Devices(DeviceSetupNative.MonitorClass, presentOnly: false) : [],
                    full ? DriverStoreCatalog.Read(paths.InfFolder) : [],
                    apps,
                    safe);
                return DriverCleanPlanner.Plan(input, paths, display);
            });

            Add(LogLineKind.Command, $"{S.ModeAction(mode)} · {Strings.VendorName(choice)}");
            Add(LogLineKind.Output, S.LogPlan(plan));
            foreach (PlanNote note in plan.Notes)
            {
                Add(LogLineKind.Output, S.PlanNoteText(note));
            }

            DriverCleanRunner runner = _services.Host.CreateDriverCleanRunner();
            var progress = new Progress<DriverLogEntry>(entry =>
                Add(entry.Outcome == StepOutcome.Failed ? LogLineKind.Error : LogLineKind.Output, S.LogEntry(entry)));
            DriverCleanResult result = await Task.Run(() => runner.RunAsync(plan, options, progress));
            Banner.Show(
                result.Failures > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Success,
                result.Failures > 0 ? S.DriversFailures(result.Failures) : Finished(mode));
            if (!plan.EndsWithPowerAction)
            {
                await ScanAsync();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Add(LogLineKind.Error, ex.Message);
            Banner.Show(InfoBarSeverity.Error, ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task DetectAsync()
    {
        IsBusy = true;
        try
        {
            Lines.Clear();
            Add(LogLineKind.Command, S.DriversScanning);
            await ScanAsync();
            Choice = GpuVendors.Preferred(_adapters, _options.RememberLastGpu ? _options.LastChoice : null);
            IsLoaded = true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task RestartToSafeModeAsync()
    {
        IsBusy = true;
        try
        {
            SafeModeBoot boot = _services.Host.CreateSafeModeBoot(LaunchRouting.LauncherExecutable);
            SafeBootResult result = await Task.Run(() => boot.ArmAsync(network: false));
            if (result != SafeBootResult.Armed)
            {
                Banner.Show(InfoBarSeverity.Error, S.SafeModeFailed);
                return;
            }

            Banner.Show(InfoBarSeverity.Warning, S.SafeModeArmed);
            await Task.Run(() => ProcessRun.RunAsync(
                Path.Combine(Host.NiskalaHost.System32, "shutdown.exe"),
                DriverCleanRunner.PowerArguments(CleanMode.CleanAndRestart),
                TimeSpan.FromSeconds(30),
                CancellationToken.None));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task RestoreUpdateDefaultsAsync() => ApplyUpdatePolicyAsync(prevent: false);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void ResetOptions()
    {
        Save(_options.Reset());
        SyncRows();
        OnPropertyChanged(nameof(ShowSafeModeAdvice));
        OnPropertyChanged(nameof(RestorePointStatus));
    }

    partial void OnChoiceChanged(VendorChoice value)
    {
        foreach (VendorRow row in Vendors)
        {
            row.IsSelected = row.Choice == value;
        }
    }

    partial void OnPreventUpdatesChanged(bool value)
    {
        if (!_syncing)
        {
            _ = ApplyUpdatePolicyAsync(value);
        }
    }

    private async Task ScanAsync()
    {
        (SystemSummary summary, IReadOnlyList<DisplayAdapter> adapters, DriverUpdatePolicy policy) = await Task.Run(() =>
            (SystemDisplay.Summary(), DisplayAdapterScanner.Scan(SystemDisplay.Instance), WindowsUpdateDrivers.Read()));
        _adapters = adapters;
        SystemText = S.SystemLine(summary);
        IsSafeMode = summary.IsSafeMode;
        Add(LogLineKind.Output, S.LogOs(summary));
        if (!summary.IsSafeMode)
        {
            Add(LogLineKind.Output, S.LogNotSafeMode);
        }

        if (adapters.Count == 0)
        {
            Add(LogLineKind.Error, S.LogNoGpu);
        }

        foreach (DisplayAdapter adapter in adapters)
        {
            foreach (string line in S.LogAdapter(adapter))
            {
                Add(LogLineKind.Output, line);
            }
        }

        Add(LogLineKind.Output, S.LogUpdatePolicy(policy.IsPrevented));
        SetPreventUpdates(policy.IsPrevented);
        RebuildVendors();
    }

    private async Task ApplyUpdatePolicyAsync(bool prevent)
    {
        IsBusy = true;
        try
        {
            TransactionRecord record = await Task.Run(() => _services.Host.ApplyDriverUpdatePolicy(prevent));
            SettingChange? problem = record.Settings.FirstOrDefault(s => s.Status is SettingStatus.Failed or SettingStatus.Skipped);
            if (problem is not null)
            {
                Banner.Show(InfoBarSeverity.Error, S.WuNotChanged + problem.Detail);
                SetPreventUpdates(WindowsUpdateDrivers.Read().IsPrevented);
                return;
            }

            SetPreventUpdates(prevent);
            Banner.Show(InfoBarSeverity.Success, prevent ? S.WuApplied : S.WuDefaults);
            Add(LogLineKind.Output, S.LogUpdatePolicy(prevent));
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SetPreventUpdates(bool value)
    {
        _syncing = true;
        PreventUpdates = value;
        _syncing = false;
    }

    private void OnOptionChanged(DriverOptionRow row)
    {
        if (_syncing)
        {
            return;
        }

        Save(DriverOptionTable.With(_options, row.Option, row.IsChecked));
        SyncRows();
        OnPropertyChanged(nameof(ShowSafeModeAdvice));
        OnPropertyChanged(nameof(RestorePointStatus));
    }

    private void Save(DriverCleanOptions options)
    {
        _options = options;
        _store.Save(options);
    }

    private void SyncRows()
    {
        _syncing = true;
        foreach ((DriverOption option, DriverOptionRow row) in _rows)
        {
            row.IsChecked = DriverOptionTable.Get(_options, option);
            row.IsEnabled = DriverOptionTable.ParentOf(option) is not { } parent || DriverOptionTable.Get(_options, parent);
        }

        _syncing = false;
    }

    private void RebuildVendors()
    {
        Vendors.Clear();
        foreach (VendorChoice choice in GpuVendors.Choices)
        {
            bool detected = choice != VendorChoice.All && _adapters.Any(a => GpuVendors.ChoiceFor(a.Vendor) == choice);
            Vendors.Add(new VendorRow(choice, detected) { IsSelected = choice == Choice });
        }
    }

    private string Finished(CleanMode mode) => mode switch
    {
        CleanMode.ShaderCacheOnly => S.CacheDone,
        CleanMode.CleanWithoutRestart => S.DriversDoneNoRestart,
        _ => $"{S.DriversDone} {S.PowerPending(mode)}",
    };

    private DriverOptionRowCollection OptionsOf(OptionTab tab) => tab switch
    {
        OptionTab.Nvidia => NvidiaOptions,
        OptionTab.Amd => AmdOptions,
        OptionTab.Intel => IntelOptions,
        OptionTab.Qualcomm => QualcommOptions,
        _ => GeneralOptions,
    };

    private DriverOptionRowCollection ExpertOptions(OptionTab tab) => tab switch
    {
        OptionTab.Intel => IntelExpertOptions,
        OptionTab.Qualcomm => QualcommExpertOptions,
        _ => [],
    };

    private void Add(LogLineKind kind, string text) => Lines.Add(new LogLine(text, kind));
}

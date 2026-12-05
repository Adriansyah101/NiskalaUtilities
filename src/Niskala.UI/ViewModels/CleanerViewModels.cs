using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Niskala.Cleaner;
using Niskala.Cleaner.Execution;
using Niskala.Cleaner.Rules;
using Niskala.Cleaner.Scanning;
using Niskala.Core.Models;
using Niskala.Host;
using Niskala.Optimizer.Resources;
using Niskala.UI.Services;

namespace Niskala.UI.ViewModels;

public sealed partial class HindranceRow : ObservableObject
{
    private readonly QuickScanViewModel _owner;

    internal HindranceRow(QuickScanViewModel owner, StartupHindrance hindrance)
    {
        _owner = owner;
        Hindrance = hindrance;
    }

    public StartupHindrance Hindrance { get; }

    public string Name => Hindrance.Name;

    public string Detail => HindranceText.Detail(Hindrance);

    public string ImpactText => Strings.Current.ImpactBadge(Hindrance.Impact);

    public bool IsHigh => HindranceText.IsHigh(Hindrance);

    public string SizeText => Strings.Current.ProgramSize(Hindrance.ProgramBytes);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSwitchOff), nameof(StateText))]
    public partial bool IsOff { get; set; }

    public bool CanSwitchOff => !IsOff;

    public string StateText => IsOff ? Strings.Current.DisabledState : string.Empty;

    [RelayCommand]
    private Task SwitchOffAsync() => _owner.SwitchOffAsync(this);

    [RelayCommand]
    private void OpenInResources() => _owner.OpenInResources(this);
}

public static class HindranceText
{
    public static string Detail(StartupHindrance hindrance)
    {
        ArgumentNullException.ThrowIfNull(hindrance);
        return string.Join(" · ", new[] { hindrance.Publisher, hindrance.Source }.Where(s => !string.IsNullOrEmpty(s)));
    }

    public static bool IsHigh(StartupHindrance hindrance)
    {
        ArgumentNullException.ThrowIfNull(hindrance);
        return hindrance.Impact == BootImpact.High;
    }

    public static int ResourceTab(StartupHindrance hindrance)
    {
        ArgumentNullException.ThrowIfNull(hindrance);
        return Enum.TryParse(hindrance.Source, out ResourceKind kind) ? ResourcesViewModel.TabOf(kind) : 0;
    }
}

public sealed partial class QuickScanViewModel : TaskViewModel
{
    internal QuickScanViewModel(UiServices services)
        : base(services)
    {
        PropertyChanged += OnOwnChanged;
    }

    public CleanRuleRowCollection Rows { get; } = [];

    public CleanGroupRowCollection SystemGroups { get; } = [];

    public CleanGroupRowCollection BrowserGroups { get; } = [];

    public HindranceRowCollection Startup { get; } = [];

    public const string NoTotal = "-";

    [ObservableProperty]
    public partial string SystemTotal { get; set; } = NoTotal;

    [ObservableProperty]
    public partial string BrowserTotal { get; set; } = NoTotal;

    [ObservableProperty]
    public partial string StartupTotal { get; set; } = NoTotal;

    [ObservableProperty]
    public partial string Locked { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartupEmpty))]
    public partial bool StartupScanned { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCleanable), nameof(CanClean), nameof(ScanIsPrimary), nameof(NoBrowserFindings))]
    public partial bool HasResults { get; set; }

    [ObservableProperty]
    public partial bool CreateRestorePoint { get; set; } = !AppPrefs.Current.SkipRestorePoints;

    public string StartupEmpty => !StartupScanned ? S.StartupIdle : Startup.Count == 0 ? S.StartupNone : string.Empty;

    public bool HasCleanable => HasResults && Rows.Any(r => r.IsChecked && r.IsReady);

    public bool CanClean => HasCleanable && IsIdle;

    public bool ScanIsPrimary => !HasCleanable;

    public bool NoBrowserFindings => HasResults && BrowserGroups.Count == 0;

    [RelayCommand]
    private Task ScanAsync() => RunAsync(async token =>
    {
        Status = S.Scanning;
        CleanRuleCatalog catalog = Services.Catalog;
        QuickScanReport report = await Task.Run(() => Services.Host.CreateQuickScanner(catalog).Scan(cancellationToken: token), token);
        Rows.Clear();
        foreach (RulePreview preview in report.System.Concat(report.Browsers))
        {
            var row = new CleanRuleRow(preview.Rule, preview.State == PreviewState.Ready) { Preview = preview };
            row.PropertyChanged += OnRowChanged;
            Rows.Add(row);
        }

        SystemGroups.Clear();
        BrowserGroups.Clear();
        foreach (CleanGroupRow group in CleanGroups.Quick(Rows, S))
        {
            (group.IsBrowser ? BrowserGroups : SystemGroups).Add(group);
            if (group.IsBrowser)
            {
                _ = Services.BrandIcons.ApplyAsync(group);
            }
        }

        Startup.Clear();
        foreach (StartupHindrance hindrance in report.Startup)
        {
            Startup.Add(new HindranceRow(this, hindrance));
        }

        SystemTotal = Format.Bytes(report.SystemBytes);
        BrowserTotal = Format.Bytes(report.BrowserBytes);
        StartupTotal = Format.Number(report.Startup.Count);
        Locked = S.BrowsersStillOpen(report.LockedBrowsers);
        StartupScanned = true;
        OnPropertyChanged(nameof(StartupEmpty));
        HasResults = true;
        RaiseSelection();
    });

    [RelayCommand]
    private Task CleanAsync() => RunAsync(async token =>
    {
        RulePreview[] chosen = [.. Rows.Where(r => r.IsChecked && r.IsReady).Select(r => r.Preview!)];
        if (chosen.Length == 0)
        {
            Info = S.ScanFirst;
            return;
        }

        CleanRun run = await CleanFlow.RunAsync(Services, chosen, "quick-scan", S.NavQuickScan, permanent: false, CreateRestorePoint, status => Post(() => Status = status), token);
        Info = S.CleanFinished(run);
        Services.History.Invalidate();
        HasResults = false;
        Locked = string.Empty;
        SystemGroups.Clear();
        BrowserGroups.Clear();
        Rows.Clear();
        RaiseSelection();
    });

    internal async Task SwitchOffAsync(HindranceRow row)
    {
        Error = string.Empty;
        ResourceControl control = Services.Host.CreateResourceControl();
        ResourceChange? change = await Task.Run(() => control.List().FirstOrDefault(i => i.Id == row.Hindrance.Id) is { } item ? control.SetEnabled(item, enabled: false) : null);
        if (change is { Succeeded: true })
        {
            row.IsOff = true;
            Services.History.Invalidate();
            Services.Resources.Invalidate();
        }
        else
        {
            Error = S.SwitchFailed(row.Name, change?.Setting.Detail);
        }
    }

    internal void OpenInResources(HindranceRow row)
    {
        Services.Resources.Tab = HindranceText.ResourceTab(row.Hindrance);
        Services.Navigate(Section.Resources);
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CleanRuleRow.IsChecked) or nameof(CleanRuleRow.Preview))
        {
            RaiseSelection();
        }
    }

    private void OnOwnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IsBusy))
        {
            OnPropertyChanged(nameof(CanClean));
        }
    }

    private void RaiseSelection()
    {
        OnPropertyChanged(nameof(HasCleanable));
        OnPropertyChanged(nameof(CanClean));
        OnPropertyChanged(nameof(ScanIsPrimary));
        OnPropertyChanged(nameof(NoBrowserFindings));
    }
}

public sealed partial class SelectiveCleanViewModel : TaskViewModel
{
    private readonly HashSet<string> _missing = new(StringComparer.OrdinalIgnoreCase);
    private CleanSelection _selection;

    internal SelectiveCleanViewModel(UiServices services)
        : base(services)
    {
        PropertyChanged += OnOwnChanged;
    }

    public CleanRuleRowCollection Rows { get; } = [];

    public CleanGroupRowCollection Groups { get; } = [];

    [ObservableProperty]
    public partial bool Permanent { get; set; }

    [ObservableProperty]
    public partial bool CreateRestorePoint { get; set; } = !AppPrefs.Current.SkipRestorePoints;

    [ObservableProperty]
    public partial string Summary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFilterAll), nameof(IsFilterFindings), nameof(IsFilterSelected), nameof(IsFilterSystem), nameof(IsFilterBrowsers))]
    public partial RuleFilter Filter { get; set; }

    [ObservableProperty]
    public partial string Locked { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectionText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasMatches { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowUninstalled { get; set; }

    public bool HasUninstalled => _missing.Count > 0;

    public bool IsFilterAll => Filter == RuleFilter.All;

    public bool IsFilterFindings => Filter == RuleFilter.WithFindings;

    public bool IsFilterSelected => Filter == RuleFilter.Selected;

    public bool IsFilterSystem => Filter == RuleFilter.System;

    public bool IsFilterBrowsers => Filter == RuleFilter.Browsers;

    public bool HasCleanable => _selection.CanClean;

    public bool CanClean => HasCleanable && IsIdle;

    public bool ScanIsPrimary => !HasCleanable;

    public void EnsureLoaded()
    {
        if (Rows.Count > 0)
        {
            return;
        }

        IReadOnlySet<string> shared = Services.SharedBrowserProcesses;
        foreach (BrowserDefinition browser in Services.Catalog.Rules.Select(r => r.Browser).OfType<BrowserDefinition>().DistinctBy(b => b.Id, StringComparer.OrdinalIgnoreCase))
        {
            if (!NiskalaHost.IsBrowserInstalled(browser, shared))
            {
                _missing.Add(browser.Id);
            }
        }

        foreach (CleanRule rule in Services.Catalog.Rules
            .OrderBy(r => RuleSections.Of(r))
            .ThenBy(r => r.Browser?.Name)
            .ThenBy(r => r.Category))
        {
            var row = new CleanRuleRow(rule, rule.Quick && !IsMissing(rule));
            row.PropertyChanged += OnRowChanged;
            Rows.Add(row);
        }

        foreach (CleanGroupRow group in CleanGroups.Selective(Rows, S, b => !_missing.Contains(b.Id)))
        {
            Groups.Add(group);
            if (group.IsBrowser)
            {
                _ = Services.BrandIcons.ApplyAsync(group);
            }
        }

        OnPropertyChanged(nameof(HasUninstalled));
        Summary = S.RulesSummary(Rows.Count(r => !IsMissing(r.Rule)), Services.Catalog.Problems.Count);
        ApplyFilter();
        RefreshSelection();
    }

    partial void OnSearchChanged(string value) => ApplyFilter();

    partial void OnFilterChanged(RuleFilter value) => ApplyFilter();

    partial void OnShowUninstalledChanged(bool value)
    {
        if (!value)
        {
            foreach (CleanRuleRow row in Rows.Where(r => IsMissing(r.Rule)))
            {
                row.IsChecked = false;
            }
        }

        ApplyFilter();
        RefreshSelection();
    }

    [RelayCommand]
    private void SelectQuick() => Apply(RulePreset.QuickScan);

    [RelayCommand]
    private void SelectSafe() => Apply(RulePreset.SafeCaches);

    [RelayCommand]
    private void SelectNone() => Apply(RulePreset.None);

    [RelayCommand]
    private Task ScanAsync() => RunAsync(async token =>
    {
        CleanRuleRow[] chosen = [.. Rows.Where(r => r.IsChecked)];
        if (chosen.Length == 0)
        {
            Info = S.ChooseRules;
            return;
        }

        Status = S.Scanning;
        IReadOnlyList<RulePreview> previews = await Task.Run(() => NiskalaHost.CreateCleanScanner().Preview([.. chosen.Select(r => r.Rule)], cancellationToken: token), token);
        foreach (CleanRuleRow row in Rows.Where(r => !r.IsChecked))
        {
            row.Preview = null;
        }

        for (int i = 0; i < chosen.Length; i++)
        {
            chosen[i].Preview = previews[i];
        }

        Locked = S.BrowsersStillOpen(RulePreviews.LockedBrowsers(previews));
        Summary = S.SelectionSummary(previews.Count(p => p.State == PreviewState.Ready), RulePreviews.ReadyBytes(previews));
        ApplyFilter();
        RefreshSelection();
    });

    [RelayCommand]
    private Task CleanAsync() => RunAsync(async token =>
    {
        RulePreview[] chosen = [.. Rows.Where(r => r.IsChecked && r.IsReady).Select(r => r.Preview!)];
        if (chosen.Length == 0)
        {
            Info = S.ScanFirst;
            return;
        }

        CleanRun run = await CleanFlow.RunAsync(Services, chosen, "selective-clean", S.NavSelectiveClean, Permanent, CreateRestorePoint, status => Post(() => Status = status), token);
        Info = S.CleanFinished(run);
        Services.History.Invalidate();
        Locked = string.Empty;
        foreach (CleanRuleRow row in Rows)
        {
            row.Preview = null;
        }

        ApplyFilter();
        RefreshSelection();
    });

    private void Apply(RulePreset preset)
    {
        foreach (CleanRuleRow row in Rows)
        {
            row.IsChecked = !IsHidden(row.Rule) && RuleFilters.Wants(row.Rule, preset);
        }

        RefreshSelection();
    }

    private void ApplyFilter()
    {
        RuleFilter filter = Filter;
        string query = Search;
        bool searching = !string.IsNullOrWhiteSpace(query);
        foreach (CleanGroupRow group in Groups)
        {
            group.Show(r => !IsHidden(r.Rule) && RuleFilters.Matches(r, filter, query));
            if (searching && group.HasVisible)
            {
                group.IsExpanded = true;
            }
        }

        HasMatches = Groups.Any(g => g.HasVisible);
    }

    private bool IsMissing(CleanRule rule) => rule.Browser is { } browser && _missing.Contains(browser.Id);

    private bool IsHidden(CleanRule rule) => !ShowUninstalled && IsMissing(rule);

    private void RefreshSelection()
    {
        _selection = CleanSelection.Of(Rows);
        SelectionText = S.SelectionBar(_selection);
        OnPropertyChanged(nameof(HasCleanable));
        OnPropertyChanged(nameof(CanClean));
        OnPropertyChanged(nameof(ScanIsPrimary));
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CleanRuleRow.IsChecked) or nameof(CleanRuleRow.Preview))
        {
            RefreshSelection();
        }
    }

    private void OnOwnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IsBusy))
        {
            OnPropertyChanged(nameof(CanClean));
        }
    }
}

internal static class CleanFlow
{
    public static Task<CleanRun> RunAsync(
        UiServices services,
        IReadOnlyList<RulePreview> previews,
        string subjectId,
        string subjectName,
        bool permanent,
        bool restorePoint,
        Action<string> status,
        CancellationToken token)
    {
        var options = new CleanRunOptions { SubjectId = subjectId, SubjectName = subjectName, Permanent = permanent, CreateRestorePoint = restorePoint };
        var progress = new Progress<CleanRunProgress>(p => status(Strings.Current.Cleaning(p.RuleId, p.Done, p.Total)));
        status(restorePoint ? Strings.Current.MakingRestorePoint : Strings.Current.Cleaning(string.Empty, 0, 0));
        return Task.Run(() => services.Host.CreateSystemCleaner().CleanAsync(previews, options, progress, token), token);
    }
}

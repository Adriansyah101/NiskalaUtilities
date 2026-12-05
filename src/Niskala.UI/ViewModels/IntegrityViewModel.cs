using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Niskala.Cleaner.Registry;
using Niskala.Guardian.Journal;
using Niskala.Host;
using Niskala.Scanner.Leftovers;
using Niskala.UI.Services;

namespace Niskala.UI.ViewModels;

public sealed partial class IssueRow : ObservableObject
{
    public IssueRow(IntegrityIssue issue)
    {
        Issue = issue;
        IsChecked = issue.Fixable;
    }

    public IntegrityIssue Issue { get; }

    public string Kind => Strings.Current.IssueKind(Issue.Kind);

    public string Glyph => Strings.IssueGlyph(Issue.Kind);

    public string Place => Issue.ValueName is { Length: > 0 } value ? $"{Issue.Path} → {value}" : Issue.Path;

    public string Detail => Issue.Fixable ? Issue.Detail : $"{Issue.Detail} · {Strings.Current.LeftAlone}";

    public string PathLabel => Issue.ItemKind == LeftoverKind.FirewallRule ? Strings.Current.RuleNameLabel : Strings.Current.KeyPathLabel;

    public string TargetLabel => Strings.Current.MissingTargetLabel;

    public string Target => Issue.Target;

    public string CopyText => RegistryEditorPath.CopyText(Issue);

    public string? EditorKey => RegistryEditorPath.LastKey(Issue);

    public bool CanOpenInEditor => EditorKey is not null;

    public bool Fixable => Issue.Fixable;

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    internal IntegrityViewModel? Owner { get; set; }

    [RelayCommand]
    private void CopyPath() => Owner?.Copy(this);

    [RelayCommand]
    private void OpenInEditor() => Owner?.OpenInEditor(this);

    [RelayCommand]
    private void Ignore() => Owner?.Ignore(this);
}

public sealed partial class IntegrityCategory : ObservableObject
{
    public IntegrityCategory(IntegrityIssueKind kind) => Kind = kind;

    public IntegrityIssueKind Kind { get; }

    public string Title => Strings.Current.CheckTitle(Kind);

    public string Glyph => Strings.IssueGlyph(Kind);

    public IssueRowCollection Rows { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountText), nameof(ShowsRows))]
    public partial bool IsOn { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountText), nameof(ShowsRows))]
    public partial int? Found { get; set; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    public string CountText => IsOn ? Strings.Current.FindingCount(Found) : Strings.Current.CheckOff;

    public bool ShowsRows => IsOn && Rows.Count > 0;


    public IEnumerable<IssueRow> Active => IsOn ? Rows : [];

    public void Fill(IEnumerable<IssueRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        Rows.Clear();
        foreach (IssueRow row in rows)
        {
            Rows.Add(row);
        }

        Found = Rows.Count;
        OnPropertyChanged(nameof(ShowsRows));
    }

    public bool Remove(IssueRow row)
    {
        if (!Rows.Remove(row))
        {
            return false;
        }

        Found = Rows.Count;
        OnPropertyChanged(nameof(ShowsRows));
        return true;
    }

    public void Reset()
    {
        Rows.Clear();
        Found = null;
        OnPropertyChanged(nameof(ShowsRows));
    }

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;
}

public sealed partial class ExclusionRow(IntegrityViewModel owner, RegistryExclusion exclusion)
{
    public RegistryExclusion Exclusion { get; } = exclusion;

    public string Place => Exclusion.ValueName is { Length: > 0 } value ? $"{Exclusion.Path} → {value}" : Exclusion.Path;

    public string Kind => Strings.Current.IssueKind(Exclusion.Kind);

    public string RestoreText => Strings.Current.ExclusionRestore;

    [RelayCommand]
    private void Restore() => owner.Restore(this);
}

public sealed partial class IntegrityViewModel : TaskViewModel
{
    private readonly RegistryExclusionStore _exclusions = NiskalaHost.CreateRegistryExclusions();
    private RegistryIntegrityScanner? _scanner;

    internal IntegrityViewModel(UiServices services)
        : base(services)
    {
        foreach (IntegrityIssueKind kind in RegistryIntegrityScanner.AllKinds)
        {
            var category = new IntegrityCategory(kind);
            category.PropertyChanged += OnCategoryChanged;
            Categories.Add(category);
        }

        PropertyChanged += OnOwnChanged;
        IgnoredTotal = _exclusions.Load().Count;
    }

    public IntegrityCategoryCollection Categories { get; } = [];

    [ObservableProperty]
    public partial string Summary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool CreateRestorePoint { get; set; } = !AppPrefs.Current.SkipRestorePoints;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EmptyText))]
    public partial bool Scanned { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IgnoredText), nameof(HasIgnored))]
    public partial int IgnoredTotal { get; set; }

    public string IgnoredText => S.IgnoredCount(IgnoredTotal);

    public bool HasIgnored => IgnoredTotal > 0;

    public ExclusionRowCollection Exclusions { get; } = [];

    public void LoadExclusions()
    {
        Exclusions.Clear();
        try
        {
            foreach (RegistryExclusion exclusion in _exclusions.Load().OrderBy(e => e.Path, StringComparer.OrdinalIgnoreCase))
            {
                Exclusions.Add(new ExclusionRow(this, exclusion));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = ex.Message;
        }

        IgnoredTotal = Exclusions.Count;
    }

    internal void Restore(ExclusionRow row)
    {
        Error = string.Empty;
        try
        {
            _exclusions.Remove(row.Exclusion);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = ex.Message;
            return;
        }

        Exclusions.Remove(row);
        IgnoredTotal = Exclusions.Count;
        Info = S.ExclusionRestored(row.Place);
    }

    public bool HasFixable => Categories.SelectMany(c => c.Active).Any(r => r.IsChecked && r.Fixable);

    public bool CanFix => HasFixable && IsIdle;

    public bool ScanIsPrimary => !HasFixable;

    public string EmptyText => !Scanned ? S.RegistryIdle : Categories.Any(c => c.ShowsRows) ? string.Empty : S.RegistryHealthy;

    [RelayCommand]
    private Task ScanAsync() => RunAsync(async token =>
    {
        IntegrityIssueKind[] kinds = [.. Categories.Where(c => c.IsOn).Select(c => c.Kind)];
        if (kinds.Length == 0)
        {
            Info = S.NoChecksOn;
            return;
        }

        Status = S.Scanning;
        _scanner ??= Services.Host.CreateIntegrityScanner();
        RegistryIntegrityScanner scanner = _scanner;
        RegistryExclusionStore exclusions = _exclusions;
        (IntegrityReport report, IReadOnlyList<RegistryExclusion> ignored) = await Task.Run(() => (scanner.Scan(kinds, token), exclusions.Load()), token);
        IReadOnlyList<IntegrityIssue> issues = RegistryExclusionStore.Without(report.Issues, ignored);
        foreach (IntegrityCategory category in Categories)
        {
            if (kinds.Contains(category.Kind))
            {
                category.Fill(issues.Where(i => i.Kind == category.Kind).Select(Row));
            }
            else
            {
                category.Reset();
            }
        }

        IgnoredTotal = ignored.Count;
        Scanned = true;
        Refresh();
    });

    [RelayCommand]
    private Task FixAsync() => RunAsync(async token =>
    {
        IssueRow[] rows = [.. Categories.SelectMany(c => c.Active).Where(r => r.IsChecked && r.Fixable)];
        if (rows.Length == 0 || _scanner is not { } scanner)
        {
            Info = S.ScanFirst;
            return;
        }

        IntegrityIssue[] chosen = [.. rows.Select(r => r.Issue)];
        Status = CreateRestorePoint ? S.MakingRestorePoint : S.Repairing;
        bool restorePoint = CreateRestorePoint;
        RegistryIntegrityFixer fixer = Services.Host.CreateIntegrityFixer(scanner);
        IntegrityFix fix = await Task.Run(() => fixer.FixAsync(chosen, restorePoint, null, token), token);
        TransactionRecord transaction = fix.Result.Transaction;
        int fixedCount = transaction.Items.Count(i => i.Status == RemovalStatus.Removed);
        int failed = transaction.Items.Count(i => i.Status == RemovalStatus.Failed);
        Info = S.IntegrityFixed(fixedCount, failed, fix.NoLongerBroken.Count, transaction.Id);
        Services.History.Invalidate();
        foreach (IssueRow row in rows)
        {
            Categories.First(c => c.Kind == row.Issue.Kind).Remove(row);
        }

        Refresh();
    });

    [RelayCommand]
    private void SelectAll() => Check(true);

    [RelayCommand]
    private void SelectNone() => Check(false);

    [RelayCommand]
    private void ClearIgnored()
    {
        Error = string.Empty;
        try
        {
            int count = _exclusions.Clear();
            Exclusions.Clear();
            IgnoredTotal = 0;
            Info = S.IgnoreCleared(count);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = ex.Message;
        }
    }

    internal void Ignore(IssueRow row)
    {
        Error = string.Empty;
        try
        {
            _exclusions.Add(row.Issue, DateTimeOffset.Now);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = ex.Message;
            return;
        }

        Categories.First(c => c.Kind == row.Issue.Kind).Remove(row);
        IgnoredTotal = _exclusions.Load().Count;
        Info = S.IgnoredOne(row.Place);
        Refresh();
    }

    internal void Copy(IssueRow row)
    {
        Error = string.Empty;
        if (ClipboardText.TrySet(row.CopyText) is { } failure)
        {
            Error = failure;
            return;
        }

        Info = S.PathCopied;
    }

    internal void OpenInEditor(IssueRow row)
    {
        Error = string.Empty;
        if (row.EditorKey is { } key && RegistryEditorLauncher.Open(key) is { } failure)
        {
            Error = S.RegistryEditorFailed(failure);
        }
    }

    private IssueRow Row(IntegrityIssue issue)
    {
        var row = new IssueRow(issue) { Owner = this };
        row.PropertyChanged += OnRowChanged;
        return row;
    }

    private void Check(bool value)
    {
        foreach (IssueRow row in Categories.SelectMany(c => c.Active).Where(r => r.Fixable))
        {
            row.IsChecked = value;
        }
    }

    private void Refresh()
    {
        IssueRow[] active = [.. Categories.SelectMany(c => c.Active)];
        Summary = Scanned ? S.IntegritySummary(active.Length, active.Count(r => r.Fixable)) : string.Empty;
        OnPropertyChanged(nameof(EmptyText));
        RaiseFixable();
    }

    private void RaiseFixable()
    {
        OnPropertyChanged(nameof(HasFixable));
        OnPropertyChanged(nameof(CanFix));
        OnPropertyChanged(nameof(ScanIsPrimary));
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IssueRow.IsChecked))
        {
            RaiseFixable();
        }
    }

    private void OnCategoryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IntegrityCategory.IsOn))
        {
            Refresh();
        }
    }

    private void OnOwnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IsBusy))
        {
            OnPropertyChanged(nameof(CanFix));
        }
    }
}

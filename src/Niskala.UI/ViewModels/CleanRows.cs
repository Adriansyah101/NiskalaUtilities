using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Media;
using Niskala.Cleaner.Rules;
using Niskala.Cleaner.Scanning;
using Niskala.UI.Services;

namespace Niskala.UI.ViewModels;

public enum RuleFilter
{
    All,
    WithFindings,
    Selected,
    System,
    Browsers,
}

public enum RulePreset
{
    QuickScan,
    SafeCaches,
    None,
}

public readonly record struct CleanSelection(int Rules, int Files, long Bytes, int Measured, int Ready)
{
    public bool CanClean => Ready > 0;

    public static CleanSelection Of(IEnumerable<CleanRuleRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        int rules = 0;
        int files = 0;
        int measured = 0;
        int ready = 0;
        long bytes = 0;
        foreach (CleanRuleRow row in rows.Where(r => r.IsChecked))
        {
            rules++;
            if (row.Preview is not { } preview)
            {
                continue;
            }

            measured++;
            if (row.IsReady)
            {
                ready++;
                files += preview.Count;
                bytes += preview.Bytes;
            }
        }

        return new CleanSelection(rules, files, bytes, measured, ready);
    }
}

public sealed class PreviewFileRow
{
    public PreviewFileRow(CleanFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        Path = file.Path;
        Bytes = file.Bytes;
        Name = System.IO.Path.GetFileName(file.Path);
        Folder = System.IO.Path.GetDirectoryName(file.Path) ?? string.Empty;
        Size = Format.Bytes(file.Bytes);
    }

    public string Path { get; }

    public long Bytes { get; }

    public string Name { get; }

    public string Folder { get; }

    public string Size { get; }
}

public sealed partial class CleanRuleRow : ObservableObject
{
    public const int PreviewLimit = 12;

    private static readonly PreviewFileList NoFiles = [];
    private PreviewFileList? _files;

    public CleanRuleRow(CleanRule rule, bool isChecked)
    {
        Rule = rule;
        IsChecked = isChecked;
    }

    public CleanRule Rule { get; }

    public string Name => Rule.DisplayName(Strings.Current.Indonesian);

    public string ShortName => Rule.Name.For(Strings.Current.Indonesian);

    public string Description => Rule.Description?.For(Strings.Current.Indonesian) ?? string.Empty;

    public string Traits => Strings.Current.RuleTraits(Rule);

    public string Glyph => Strings.CategoryGlyph(Rule.Category);

    public RuleSection Section => RuleSections.Of(Rule);

    public string GroupKey => RuleSections.Key(Rule);

    public PersonalTrace Trace => RuleSections.TraceOf(Rule);

    public bool HasTrace => Trace != PersonalTrace.None;

    public string TraceBadge => Strings.Current.TraceBadge(Trace);

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary), nameof(IsReady), nameof(CanExpand), nameof(Files), nameof(Hidden), nameof(MoreText), nameof(HasMore), nameof(Bytes), nameof(FileCount))]
    public partial RulePreview? Preview { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExpandGlyph), nameof(Files))]
    public partial bool IsExpanded { get; set; }

    public string Summary => Preview is null ? Strings.Current.NotScanned : Strings.Current.PreviewSummary(Preview);

    public bool IsReady => Preview?.State == PreviewState.Ready;

    public bool CanExpand => IsReady;

    public long Bytes => IsReady ? Preview!.Bytes : 0;

    public int FileCount => IsReady ? Preview!.Count : 0;

    public PreviewFileList Files => IsExpanded && IsReady ? _files ??= Build() : NoFiles;

    public int Hidden => IsReady ? Math.Max(0, Preview!.Count - PreviewLimit) : 0;

    public bool HasMore => Hidden > 0;

    public string MoreText => HasMore ? Strings.Current.MoreFiles(Hidden) : string.Empty;

    public string ExpandGlyph => IsExpanded ? "" : "";

    partial void OnPreviewChanged(RulePreview? value)
    {
        _files = null;
        if (value?.State != PreviewState.Ready)
        {
            IsExpanded = false;
        }
    }

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = CanExpand && !IsExpanded;

    private PreviewFileList Build()
    {
        var list = new PreviewFileList();
        list.AddRange(Preview!.Largest(PreviewLimit).Select(f => new PreviewFileRow(f)));
        return list;
    }
}

public sealed partial class CleanGroupRow : ObservableObject
{
    private bool _quiet;

    public CleanGroupRow(string key, string title, BrandBadge badge, bool onlyReady, BrowserDefinition? browser = null, bool isInstalled = true)
    {
        ArgumentNullException.ThrowIfNull(badge);
        Key = key;
        Title = title;
        Badge = badge;
        OnlyReady = onlyReady;
        Browser = browser;
        IsInstalled = isInstalled;
    }

    public string Key { get; }

    public string Title { get; }

    public BrandBadge Badge { get; }

    public string Glyph => Badge.Glyph;

    public bool OnlyReady { get; }

    public BrowserDefinition? Browser { get; }

    public bool IsBrowser => Browser is not null;

    public bool IsInstalled { get; }

    public bool ShowsNotInstalled => !IsInstalled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIcon), nameof(ShowsMonogram), nameof(ShowsGlyph))]
    public partial ImageSource? Icon { get; set; }

    public bool HasIcon => Icon is not null;

    public bool ShowsMonogram => !HasIcon && Badge.IsMonogram;

    public bool ShowsGlyph => !HasIcon && !Badge.IsMonogram;

    public CleanRuleRowCollection Rows { get; } = [];

    public CleanRuleRowCollection Visible { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExpandGlyph))]
    public partial bool IsExpanded { get; set; }

    public string ExpandGlyph => IsExpanded ? "" : "";

    public bool? IsChecked
    {
        get
        {
            CleanRuleRow[] candidates = [.. Candidates()];
            int on = candidates.Count(r => r.IsChecked);
            return on == 0 ? false : on == candidates.Length ? true : null;
        }

        set
        {
            if (value is not bool chosen || IsChecked == chosen)
            {
                return;
            }

            _quiet = true;
            try
            {
                foreach (CleanRuleRow row in Candidates())
                {
                    row.IsChecked = chosen;
                }
            }
            finally
            {
                _quiet = false;
            }

            Refresh();
        }
    }

    public bool CanCheck => Candidates().Any();

    public int CheckedCount => Rows.Count(r => r.IsChecked);

    public string RuleTally => Strings.Current.RuleTally(CheckedCount, Rows.Count);

    public long Bytes => Rows.Sum(r => r.Bytes);

    public int Files => Rows.Sum(r => r.FileCount);

    public bool Scanned => Rows.Any(r => r.Preview is not null);

    public string Subtotal => Strings.Current.GroupSubtotal(Bytes, Files, Scanned);

    public bool HasVisible => Visible.Count > 0;

    public bool IsEmpty => Rows.Count == 0;

    public void Add(CleanRuleRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        Rows.Add(row);
        Visible.Add(row);
        row.PropertyChanged += OnRowChanged;
    }

    public void Show(Func<CleanRuleRow, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        Visible.Clear();
        foreach (CleanRuleRow row in Rows.Where(predicate))
        {
            Visible.Add(row);
        }

        OnPropertyChanged(nameof(HasVisible));
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(IsChecked));
        OnPropertyChanged(nameof(CanCheck));
        OnPropertyChanged(nameof(CheckedCount));
        OnPropertyChanged(nameof(RuleTally));
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(HasVisible));
    }

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;

    private IEnumerable<CleanRuleRow> Candidates() => OnlyReady ? Rows.Where(r => r.IsReady) : Rows;

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_quiet && e.PropertyName is nameof(CleanRuleRow.IsChecked) or nameof(CleanRuleRow.Preview))
        {
            Refresh();
        }
    }
}

public static class CleanGroups
{
    public static IReadOnlyList<CleanGroupRow> Quick(IEnumerable<CleanRuleRow> rows, Strings s) => Build(rows, s, onlyReady: true, isInstalled: null);

    public static IReadOnlyList<CleanGroupRow> Selective(IEnumerable<CleanRuleRow> rows, Strings s, Func<BrowserDefinition, bool>? isInstalled = null) =>
        Build(rows, s, onlyReady: false, isInstalled);

    private static List<CleanGroupRow> Build(IEnumerable<CleanRuleRow> rows, Strings s, bool onlyReady, Func<BrowserDefinition, bool>? isInstalled)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(s);
        CleanRuleRow[] all = [.. rows];
        var groups = new List<CleanGroupRow>();
        foreach (RuleSection section in RuleSections.SystemOrder)
        {
            CleanRuleRow[] members = [.. all.Where(r => r.Rule.Browser is null && r.Section == section)];
            if (members.Length > 0)
            {
                groups.Add(Fill(new CleanGroupRow(section.ToString(), s.SectionTitle(section), BrandBadge.ForSection(section), onlyReady), members));
            }
        }

        CompareInfo compare = s.Culture.CompareInfo;
        var browsers = all
            .Where(r => r.Rule.Browser is not null)
            .GroupBy(r => r.GroupKey, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Browser: g.First().Rule.Browser!, Rows: g.ToArray()))
            .Select(g => (g.Browser, g.Rows, Installed: isInstalled?.Invoke(g.Browser) ?? true))
            .OrderByDescending(g => g.Installed)
            .ThenBy(g => g.Browser.Name, Comparer<string>.Create((a, b) => compare.Compare(a, b, CompareOptions.IgnoreCase)));
        foreach ((BrowserDefinition browser, CleanRuleRow[] members, bool installed) in browsers)
        {
            groups.Add(Fill(new CleanGroupRow(RuleSections.Key(members[0].Rule), browser.Name, BrandBadge.ForBrowser(browser), onlyReady, browser, installed), members));
        }

        return groups;
    }

    private static CleanGroupRow Fill(CleanGroupRow group, IEnumerable<CleanRuleRow> members)
    {
        foreach (CleanRuleRow row in members)
        {
            group.Add(row);
        }

        return group;
    }
}

public static class RuleFilters
{
    private const CompareOptions SearchOptions = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    public static bool Matches(CleanRuleRow row, RuleFilter filter, string? query)
    {
        ArgumentNullException.ThrowIfNull(row);
        bool kept = filter switch
        {
            RuleFilter.WithFindings => row.IsReady,
            RuleFilter.Selected => row.IsChecked,
            RuleFilter.System => row.Rule.Browser is null,
            RuleFilter.Browsers => row.Rule.Browser is not null,
            _ => true,
        };
        return kept && Contains(row, query);
    }

    public static bool Wants(CleanRule rule, RulePreset preset)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return preset switch
        {
            RulePreset.QuickScan => rule.Quick,
            RulePreset.SafeCaches => RuleSections.IsSafeCache(rule),
            _ => false,
        };
    }

    private static bool Contains(CleanRuleRow row, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        CompareInfo compare = Strings.Current.Culture.CompareInfo;
        string text = query.Trim();
        return new[] { row.Name, row.Description, Strings.Current.SectionTitle(row.Section), row.TraceBadge }
            .Any(field => field.Length > 0 && compare.IndexOf(field, text, SearchOptions) >= 0);
    }
}

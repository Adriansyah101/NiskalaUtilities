using Microsoft.UI.Xaml;
using Niskala.UI.Services;
using Niskala.Updater;

namespace Niskala.UI.ViewModels;

public sealed record ReleaseLayout(ReleaseEntry? Latest, IReadOnlyList<ReleaseEntry> History)
{
    public bool ShowsLatest => Latest is not null;

    public static ReleaseLayout Arrange(IReadOnlyList<ReleaseEntry> bundled, UpdateCheck? check)
    {
        ArgumentNullException.ThrowIfNull(bundled);
        ReleaseEntry? latest = check is { IsAvailable: true, Latest: { } version } && !bundled.Any(e => e.Is(version))
            ? ReleaseNotesParser.ParseRelease(check.Notes, version, check.Published)
            : null;
        return new ReleaseLayout(latest, bundled);
    }
}

public sealed class ReleaseItemRow(ReleaseItem item)
{
    public const double IndentStep = 18;

    public string Text { get; } = item.Text;

    public int Level { get; } = item.Level;

    public Thickness Indent => new(Level * IndentStep, 0, 0, 0);
}

public sealed class ReleaseSectionRow
{
    public ReleaseSectionRow(ReleaseSection section, Strings strings)
    {
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(strings);
        Category = section.Category;
        Title = strings.ReleaseCategoryName(section.Category, section.Title);
        Items.AddRange(section.Items.Select(i => new ReleaseItemRow(i)));
    }

    public ReleaseCategory Category { get; }

    public string Title { get; }

    public bool HasTitle => Title.Length > 0;

    public ReleaseItemList Items { get; } = [];
}

public sealed class ReleaseCard
{
    public ReleaseCard(ReleaseEntry entry, Strings strings, bool latest = false)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(strings);
        Entry = entry;
        IsLatest = latest;
        VersionText = entry.Version.Length == 0 ? string.Empty : $"v{entry.Version}";
        DateText = entry.Date is { } date ? (latest ? strings.ReleasePublishedOn(Format.Date(date)) : Format.Date(date)) : string.Empty;
        Sections.AddRange(entry.Sections.Where(s => s.Items.Count > 0).Select(s => new ReleaseSectionRow(s, strings)));
        EmptyText = Sections.Count == 0 ? strings.UpdatePromptNoNotes : string.Empty;
    }

    public static ReleaseCard None { get; } = new(new ReleaseEntry(string.Empty, null, []), Strings.Current);

    public ReleaseEntry Entry { get; }

    public bool IsLatest { get; }

    public string VersionText { get; }

    public string DateText { get; }

    public string EmptyText { get; }

    public ReleaseSectionList Sections { get; } = [];
}

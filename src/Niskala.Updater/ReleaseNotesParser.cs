using System.Globalization;
using System.Text.RegularExpressions;

namespace Niskala.Updater;

public enum ReleaseCategory
{
    Added,
    Improved,
    Fixed,
    Other,
}

public sealed record ReleaseItem(string Text, int Level = 0);

public sealed record ReleaseSection(ReleaseCategory Category, string Title, IReadOnlyList<ReleaseItem> Items);

public sealed record ReleaseEntry(string Version, DateOnly? Date, IReadOnlyList<ReleaseSection> Sections)
{
    public ReleaseVersion? Parsed => ReleaseVersion.TryParse(Version, out ReleaseVersion? version) ? version : null;

    public bool HasItems => Sections.Any(s => s.Items.Count > 0);

    public IEnumerable<ReleaseItem> Items => Sections.SelectMany(s => s.Items);

    public bool Is(ReleaseVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return Parsed is { } parsed && parsed.CompareTo(version) == 0;
    }
}

public static partial class ReleaseNotesParser
{
    private const string DateFormat = "yyyy-MM-dd";
    private const char LabelEnd = ':';

    public static IReadOnlyList<ReleaseEntry> Parse(string? markdown)
    {
        var entries = new List<ReleaseEntry>();
        Builder? current = null;
        foreach (NoteLine line in PatchNotes.Parse(markdown))
        {
            if (line.Kind is NoteKind.Title or NoteKind.Heading && Heading(line.Text) is { } heading)
            {
                current?.AddTo(entries);
                current = new Builder(heading.Version, heading.Date);
                continue;
            }

            current?.Add(line);
        }

        current?.AddTo(entries);
        return entries;
    }

    public static ReleaseEntry ParseRelease(string? markdown, ReleaseVersion version, DateTimeOffset? published = null)
    {
        ArgumentNullException.ThrowIfNull(version);
        DateOnly? fallback = published is { } when ? DateOnly.FromDateTime(when.Date) : null;
        IReadOnlyList<ReleaseEntry> entries = Parse(markdown);
        if (entries.FirstOrDefault(e => e.Is(version)) is { } match)
        {
            return match with { Version = version.ToString(), Date = match.Date ?? fallback };
        }

        return Loose(markdown, version.ToString(), fallback);
    }

    public static IReadOnlyList<string> Highlights(string? markdown, ReleaseVersion? version = null)
    {
        ReleaseEntry entry = version is not null ? ParseRelease(markdown, version)
            : Parse(markdown).FirstOrDefault(e => e.HasItems) ?? Loose(markdown, string.Empty, null);
        return [.. entry.Items.Where(i => i.Level == 0 && i.Text.Length > 0).Select(i => i.Text)];
    }

    private static ReleaseEntry Loose(string? markdown, string version, DateOnly? date)
    {
        var builder = new Builder(version, date);
        foreach (NoteLine line in PatchNotes.Parse(markdown))
        {
            if (line.Kind is NoteKind.Title or NoteKind.Heading && Heading(line.Text) is not null)
            {
                continue;
            }

            builder.Add(line);
        }

        return builder.Build();
    }

    public static ReleaseCategory CategoryOf(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        string label = title.Trim().TrimEnd(LabelEnd).Trim().ToUpperInvariant();
        return label switch
        {
            "ADDED" or "NEW" or "FEATURES" or "NEW FEATURES" or "DITAMBAHKAN" or "BARU" => ReleaseCategory.Added,
            "IMPROVED" or "IMPROVEMENTS" or "CHANGED" or "CHANGES" or "DITINGKATKAN" => ReleaseCategory.Improved,
            "FIXED" or "FIXES" or "BUG FIXES" or "DIPERBAIKI" => ReleaseCategory.Fixed,
            _ => ReleaseCategory.Other,
        };
    }

    public static string Clean(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return LeftoverMarkup().Replace(LeadingHashes().Replace(text, string.Empty), string.Empty).Trim();
    }

    internal static (string Version, DateOnly? Date)? Heading(string text)
    {
        Match match = VersionHeading().Match(text);
        if (!match.Success || !ReleaseVersion.TryParse(match.Groups["version"].Value, out ReleaseVersion? version))
        {
            return null;
        }

        DateOnly? date = match.Groups["date"].Success && DateOnly.TryParseExact(match.Groups["date"].Value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsed)
            ? parsed
            : null;
        return (version.ToString(), date);
    }

    [GeneratedRegex(@"^(?:[^\d]*?\s)?[vV]?(?<version>\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?)(?![\d.])(?:.*?(?<date>\d{4}-\d{2}-\d{2}))?", RegexOptions.CultureInvariant)]
    private static partial Regex VersionHeading();

    [GeneratedRegex(@"\*\*|~~", RegexOptions.CultureInvariant)]
    private static partial Regex LeftoverMarkup();

    [GeneratedRegex(@"^\s*#{1,6}\s+", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingHashes();

    private sealed class Builder(string version, DateOnly? date)
    {
        private readonly List<ReleaseSection> _sections = [];
        private ReleaseCategory _category = ReleaseCategory.Other;
        private string _title = string.Empty;
        private List<ReleaseItem> _items = [];

        public void Add(NoteLine line)
        {
            switch (line.Kind)
            {
                case NoteKind.Title or NoteKind.Heading or NoteKind.Subheading:
                    Start(line.Text);
                    break;
                case NoteKind.Paragraph when line.Text.Length > 0 && CategoryOf(line.Text) != ReleaseCategory.Other:
                    Start(line.Text);
                    break;
                default:
                    if (line.Text.Length > 0)
                    {
                        _items.Add(new ReleaseItem(Clean(line.Text), line.Kind == NoteKind.Bullet ? line.Level : 0));
                    }

                    break;
            }
        }

        public ReleaseEntry Build()
        {
            Flush();
            return new ReleaseEntry(version, date, [.. _sections]);
        }

        public void AddTo(List<ReleaseEntry> entries) => entries.Add(Build());

        private void Start(string title)
        {
            Flush();
            _category = CategoryOf(title);
            _title = title.Trim().TrimEnd(LabelEnd).Trim();
        }

        private void Flush()
        {
            if (_items.Count > 0)
            {
                _sections.Add(new ReleaseSection(_category, _title, _items));
                _items = [];
            }
        }
    }
}

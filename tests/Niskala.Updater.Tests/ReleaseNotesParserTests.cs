namespace Niskala.Updater.Tests;

public sealed class ReleaseNotesParserTests
{
    private const int MaxBullet = 160;

    private const string History =
        "# Patch notes\r\n\r\nWhat changed in each release, newest first.\r\n\r\n" +
        "## v0.3.6 (2026-12-04)\r\n\r\n### Added\r\n\r\n- **Paging blocks.** Own color.\r\n  - nested `detail`\r\n\r\n### Improved\r\n\r\n- **Drawer.** Pinned footer.\r\n\r\n### Fixed\r\n\r\n- One fix.\r\n\r\n" +
        "## v0.3.5 (2026-12-01)\r\n\r\n### Added\r\n\r\n- Older item.\r\n";

    private static readonly ReleaseVersion Six = ReleaseVersion.Parse("0.3.6");

    [Fact]
    public void Versions_dates_categories_and_items_are_read_and_the_file_title_is_dropped()
    {
        IReadOnlyList<ReleaseEntry> entries = ReleaseNotesParser.Parse(History);

        Assert.Equal(["0.3.6", "0.3.5"], entries.Select(e => e.Version));
        Assert.Equal([new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 1)], entries.Select(e => e.Date!.Value));
        ReleaseEntry newest = entries[0];
        Assert.Equal([ReleaseCategory.Added, ReleaseCategory.Improved, ReleaseCategory.Fixed], newest.Sections.Select(s => s.Category));
        Assert.Equal([new ReleaseItem("Paging blocks. Own color."), new ReleaseItem("nested detail", 1)], newest.Sections[0].Items);
        Assert.DoesNotContain(entries.SelectMany(e => e.Items), i => i.Text.Contains("Patch notes", StringComparison.Ordinal) || i.Text.Contains("newest first", StringComparison.Ordinal));
        Assert.True(newest.Is(Six));
        Assert.True(newest.HasItems);
    }

    [Theory]
    [InlineData("Added", ReleaseCategory.Added)]
    [InlineData("New features", ReleaseCategory.Added)]
    [InlineData("Improvements:", ReleaseCategory.Improved)]
    [InlineData("changed", ReleaseCategory.Improved)]
    [InlineData("Bug fixes", ReleaseCategory.Fixed)]
    [InlineData("Diperbaiki", ReleaseCategory.Fixed)]
    [InlineData("Downloads", ReleaseCategory.Other)]
    public void Section_titles_map_to_categories(string title, ReleaseCategory expected) =>
        Assert.Equal(expected, ReleaseNotesParser.CategoryOf(title));

    [Fact]
    public void A_bold_label_line_starts_a_category_too()
    {
        ReleaseEntry entry = Assert.Single(ReleaseNotesParser.Parse("## v1.2.3\r\n\r\n**Fixed**\r\n\r\n- Crash on start.\r\n"));

        ReleaseSection section = Assert.Single(entry.Sections);
        Assert.Equal(ReleaseCategory.Fixed, section.Category);
        Assert.Equal("Crash on start.", Assert.Single(section.Items).Text);
        Assert.Null(entry.Date);
    }

    [Theory]
    [InlineData("# v0.3.6\r\n\r\n### Added\r\n\r\n- A\r\n")]
    [InlineData("## v0.3.6 (2026-12-04)\r\n\r\n### Added\r\n\r\n- A\r\n")]
    [InlineData("# Niskala Utilities v0.3.6\r\n\r\n### Added\r\n\r\n- A\r\n")]
    public void A_github_body_that_repeats_the_version_does_not_show_it_twice(string body)
    {
        ReleaseEntry entry = ReleaseNotesParser.ParseRelease(body, Six, new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero));

        Assert.Equal("0.3.6", entry.Version);
        ReleaseSection section = Assert.Single(entry.Sections);
        Assert.Equal(ReleaseCategory.Added, section.Category);
        Assert.Equal("A", Assert.Single(section.Items).Text);
        Assert.DoesNotContain(entry.Items, i => i.Text.Contains("0.3.6", StringComparison.Ordinal));
        Assert.NotNull(entry.Date);
    }

    [Fact]
    public void The_date_comes_from_the_heading_or_else_from_the_publish_time()
    {
        var published = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 12, 4), ReleaseNotesParser.ParseRelease("## v0.3.6 (2026-12-04)\r\n\r\n- A\r\n", Six, published).Date);
        Assert.Equal(new DateOnly(2026, 12, 5), ReleaseNotesParser.ParseRelease("- A\r\n", Six, published).Date);
        Assert.Null(ReleaseNotesParser.ParseRelease("- A\r\n", Six).Date);
    }

    [Fact]
    public void A_body_without_a_version_heading_becomes_one_entry_for_that_release()
    {
        ReleaseEntry entry = ReleaseNotesParser.ParseRelease("Smaller and faster.\r\n\r\n- **A**\r\n- B\r\n", Six);

        Assert.Equal("0.3.6", entry.Version);
        Assert.Equal(["Smaller and faster.", "A", "B"], entry.Items.Select(i => i.Text));
        Assert.All(entry.Sections, s => Assert.Equal(ReleaseCategory.Other, s.Category));
    }

    [Fact]
    public void A_body_with_another_version_keeps_the_release_version_and_drops_the_stray_heading()
    {
        ReleaseEntry entry = ReleaseNotesParser.ParseRelease("## v9.9.9\r\n\r\n- A\r\n", Six);

        Assert.Equal("0.3.6", entry.Version);
        Assert.Equal(["A"], entry.Items.Select(i => i.Text));
    }

    [Theory]
    [InlineData("- **unbalanced bold\r\n", "unbalanced bold")]
    [InlineData("- ~~gone~~ kept\r\n", "gone kept")]
    [InlineData("- `code` and [link](https://example.invalid)\r\n", "code and link")]
    public void Items_carry_no_raw_markdown(string body, string expected) =>
        Assert.Equal(expected, Assert.Single(ReleaseNotesParser.ParseRelease(body, Six).Items).Text);

    [Fact]
    public void Highlights_are_the_top_level_items_of_the_release()
    {
        Assert.Equal(["Paging blocks. Own color.", "Drawer. Pinned footer.", "One fix."], ReleaseNotesParser.Highlights(History, Six));
        Assert.Equal(["Paging blocks. Own color.", "Drawer. Pinned footer.", "One fix."], ReleaseNotesParser.Highlights(History));
        Assert.Empty(ReleaseNotesParser.Highlights(null));
    }

    [Fact]
    public void The_bundled_patch_notes_parse_into_dated_entries_with_short_items()
    {
        IReadOnlyList<ReleaseEntry> entries = ReleaseNotesParser.Parse(PatchNotes.Embedded());

        Assert.Equal("0.3.6", entries[0].Version);
        Assert.Equal([ReleaseCategory.Added, ReleaseCategory.Improved, ReleaseCategory.Fixed], entries[0].Sections.Select(s => s.Category));
        Assert.All(entries, e =>
        {
            Assert.NotNull(e.Date);
            Assert.True(e.HasItems, e.Version);
            Assert.NotNull(e.Parsed);
        });
        Assert.Equal(entries.Count, entries.Select(e => e.Version).Distinct().Count());
        Assert.All(entries[0].Items, i => Assert.True(i.Text.Length < MaxBullet, i.Text));
        Assert.DoesNotContain(entries.SelectMany(e => e.Items), i => i.Text.Contains("**", StringComparison.Ordinal) || i.Text.StartsWith('#'));
    }
}

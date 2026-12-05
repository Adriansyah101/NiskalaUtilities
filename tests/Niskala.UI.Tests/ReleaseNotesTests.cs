using Niskala.UI.Services;
using Niskala.UI.ViewModels;
using Niskala.Updater;

namespace Niskala.UI.Tests;

public sealed class ReleaseNotesTests
{
    private const string GitHubBody = "# v0.4.1\r\n\r\n### Added\r\n\r\n- **Fresh thing.** It works.\r\n\r\n### Fixed\r\n\r\n- A crash.\r\n";

    private static readonly IReadOnlyList<ReleaseEntry> Bundled = ReleaseNotesParser.Parse(PatchNotes.Bundled());

    private static UpdateCheck Check(UpdateStatus status, string latest, string? notes = GitHubBody) => new(
        status,
        ReleaseVersion.Parse("0.4.0"),
        ReleaseVersion.Parse(latest),
        $"v{latest}",
        notes,
        new Uri("https://example.invalid/release"),
        new DateTimeOffset(2026, 12, 20, 8, 0, 0, TimeSpan.Zero),
        ReleaseAssets.None);

    [Theory]
    [InlineData("0.1.0")]
    [InlineData("0.1.1")]
    [InlineData("0.1.2")]
    [InlineData("0.1.3")]
    [InlineData("0.2.0")]
    [InlineData("0.3.0")]
    [InlineData("0.3.1")]
    [InlineData("0.3.2")]
    [InlineData("0.3.3")]
    [InlineData("0.3.4")]
    [InlineData("0.3.5")]
    [InlineData("0.3.6")]
    [InlineData("0.4.0")]
    public void The_desktop_app_carries_its_patch_notes(string version) =>
        Assert.True(UpdatesViewModel.Covers(Bundled, ReleaseVersion.Parse(version)));

    [Fact]
    public void A_future_version_is_not_in_the_bundled_notes() =>
        Assert.False(UpdatesViewModel.Covers(Bundled, ReleaseVersion.Parse("0.4.1")));

    [Fact]
    public void A_newer_github_release_gets_its_own_card_above_the_installed_history()
    {
        ReleaseLayout layout = ReleaseLayout.Arrange(Bundled, Check(UpdateStatus.Available, "0.4.1"));

        Assert.True(layout.ShowsLatest);
        Assert.Equal("0.4.1", layout.Latest!.Version);
        Assert.Equal(new DateOnly(2026, 12, 20), layout.Latest.Date);
        Assert.Equal([ReleaseCategory.Added, ReleaseCategory.Fixed], layout.Latest.Sections.Select(s => s.Category));
        Assert.Equal(["Fresh thing. It works.", "A crash."], layout.Latest.Items.Select(i => i.Text));
        Assert.Same(Bundled, layout.History);
        Assert.DoesNotContain(layout.History, e => e.Version == "0.4.1");
    }

    [Theory]
    [InlineData(UpdateStatus.UpToDate, "0.4.0")]
    [InlineData(UpdateStatus.Available, "0.4.0")]
    [InlineData(UpdateStatus.NoRelease, "0.4.1")]
    public void Without_a_newer_release_there_is_one_history_list_and_no_duplicate(UpdateStatus status, string latest)
    {
        ReleaseLayout layout = ReleaseLayout.Arrange(Bundled, Check(status, latest));

        Assert.False(layout.ShowsLatest);
        Assert.Null(layout.Latest);
        Assert.Single(layout.History, e => e.Version == "0.4.0");
        Assert.False(ReleaseLayout.Arrange(Bundled, null).ShowsLatest);
    }

    [Fact]
    public void A_latest_release_with_no_notes_still_shows_its_card_with_a_placeholder()
    {
        ReleaseLayout layout = ReleaseLayout.Arrange(Bundled, Check(UpdateStatus.Available, "0.4.1", notes: null));
        var card = new ReleaseCard(layout.Latest!, Strings.For(false), latest: true);

        Assert.Equal("v0.4.1", card.VersionText);
        Assert.Empty(card.Sections);
        Assert.NotEmpty(card.EmptyText);
    }

    [Theory]
    [InlineData(false, "Added", "Improved", "Fixed", "Published ")]
    [InlineData(true, "Ditambahkan", "Ditingkatkan", "Diperbaiki", "Terbit ")]
    public void A_card_shows_version_date_and_localized_categories(bool indonesian, string added, string improved, string fixedTitle, string published)
    {
        Strings s = Strings.For(indonesian);
        ReleaseEntry entry = Bundled.First(e => e.Version == "0.3.6");

        var card = new ReleaseCard(entry, s);
        var latest = new ReleaseCard(ReleaseLayout.Arrange(Bundled, Check(UpdateStatus.Available, "0.4.1")).Latest!, s, latest: true);

        Assert.Equal("v0.3.6", card.VersionText);
        Assert.Equal(new DateOnly(2026, 12, 4).ToString("d MMM yyyy", Strings.Current.Culture), card.DateText);
        Assert.Equal([added, improved, fixedTitle], card.Sections.Select(r => r.Title));
        Assert.All(card.Sections, r => Assert.True(r.HasTitle && r.Items.Count > 0));
        Assert.Empty(card.EmptyText);
        Assert.False(card.IsLatest);
        Assert.True(latest.IsLatest);
        Assert.StartsWith(published, latest.DateText, StringComparison.Ordinal);
        Assert.Equal([added, fixedTitle], latest.Sections.Select(r => r.Title));
    }

    [Fact]
    public void Other_sections_keep_their_own_title()
    {
        var row = new ReleaseSectionRow(new ReleaseSection(ReleaseCategory.Other, "Downloads", [new ReleaseItem("x")]), Strings.For(false));

        Assert.Equal("Downloads", row.Title);
        Assert.False(new ReleaseSectionRow(new ReleaseSection(ReleaseCategory.Other, string.Empty, [new ReleaseItem("x")]), Strings.For(false)).HasTitle);
    }

    [Fact]
    public void Nested_items_get_a_hanging_indent_by_level()
    {
        Assert.Equal(0, new ReleaseItemRow(new ReleaseItem("top")).Indent.Left);
        Assert.Equal(36, new ReleaseItemRow(new ReleaseItem("nested", 2)).Indent.Left);
        Assert.Equal(ReleaseItemRow.IndentStep, new ReleaseItemRow(new ReleaseItem("one", 1)).Indent.Left);
    }

    [Fact]
    public void The_none_card_is_empty_and_safe_to_bind()
    {
        Assert.Empty(ReleaseCard.None.VersionText);
        Assert.Empty(ReleaseCard.None.DateText);
        Assert.Empty(ReleaseCard.None.Sections);
    }

    [Fact]
    public void The_prompt_highlights_carry_no_raw_markdown()
    {
        string notes = "# Niskala Utilities v0.4.1\r\n\r\n### Added\r\n\r\n- **Bold** item with `code` and [a link](https://example.invalid).\r\n- # Hash heading\r\n";

        (TextList highlights, int _) = UpdateOffer.Summarize(notes, ReleaseVersion.Parse("0.4.1"));

        Assert.NotEmpty(highlights);
        Assert.All(highlights, h =>
        {
            Assert.DoesNotContain("**", h, StringComparison.Ordinal);
            Assert.DoesNotContain("`", h, StringComparison.Ordinal);
            Assert.DoesNotContain("](", h, StringComparison.Ordinal);
            Assert.False(h.StartsWith('#'), h);
            Assert.DoesNotContain("0.4.1", h, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void The_updates_card_puts_the_latest_release_above_a_divided_history()
    {
        string xaml = Repo.Read("src", "Niskala.UI", "Views", "SettingsPage.xaml");

        int latest = xaml.IndexOf("x:Name=\"LatestRelease\"", StringComparison.Ordinal);
        int header = xaml.IndexOf("x:Name=\"HistoryHeader\"", StringComparison.Ordinal);
        int history = xaml.IndexOf("x:Name=\"HistoryList\"", StringComparison.Ordinal);
        Assert.True(latest > 0 && latest < header && header < history);
        Assert.Contains("ViewModel.Updates.LatestCard", xaml, StringComparison.Ordinal);
        Assert.Contains("ItemsSource=\"{x:Bind ViewModel.Updates.History}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("ViewModel.S.UpdateHistoryTitle", xaml, StringComparison.Ordinal);
        Assert.Contains("ViewModel.S.UpdateNewBadge", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("NoteRow", xaml, StringComparison.Ordinal);

        int item = xaml.IndexOf("x:Name=\"ReleaseItem\"", StringComparison.Ordinal);
        string itemGrid = xaml[item..xaml.IndexOf("</Grid>", item, StringComparison.Ordinal)];
        Assert.Contains("<ColumnDefinition Width=\"12\" />", itemGrid, StringComparison.Ordinal);
        Assert.Contains("<ColumnDefinition Width=\"*\" />", itemGrid, StringComparison.Ordinal);
        Assert.Contains("TextWrapping=\"Wrap\"", itemGrid, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, "Latest release on GitHub", "Installed version history", "New")]
    [InlineData(true, "Rilis terbaru di GitHub", "Riwayat versi terpasang", "Baru")]
    public void The_release_labels_are_localized(bool indonesian, string latest, string history, string badge)
    {
        Strings s = Strings.For(indonesian);

        Assert.Equal(latest, s.UpdateLatestOnGitHub);
        Assert.Equal(history, s.UpdateHistoryTitle);
        Assert.Equal(badge, s.UpdateNewBadge);
    }
}

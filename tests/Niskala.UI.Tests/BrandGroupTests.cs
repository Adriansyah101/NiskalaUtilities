using System.ComponentModel;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using Niskala.Cleaner.Rules;
using Niskala.UI.Services;
using Niskala.UI.ViewModels;

namespace Niskala.UI.Tests;

public sealed class BrandGroupTests
{
    private static readonly BrowserDefinition Edge = Browser("edge", "Microsoft Edge");
    private static readonly BrowserDefinition Firefox = Browser("firefox", "Mozilla Firefox");
    private static readonly BrowserDefinition Brave = Browser("brave", "Brave");

    private static BrowserDefinition Browser(string id, string name) => new()
    {
        Id = id,
        Name = name,
        Engine = BrowserEngine.Chromium,
        UserData = [new LocationDefinition { Root = CleanRoot.LocalAppData, Path = name }],
    };

    private static CleanRule Rule(string id, CleanCategory category, BrowserDefinition? browser = null, bool quick = false) => new()
    {
        Id = id,
        Category = category,
        Name = new LocalizedText { En = id, Id = id },
        Quick = quick,
        Browser = browser,
        ProfileMarker = browser is null ? null : "Preferences",
    };

    private static CleanRuleRow[] Rows() =>
    [
        new(Rule("windows.user-temp", CleanCategory.TemporaryFiles, quick: true), true),
        new(Rule("windows.crash-dumps", CleanCategory.CrashDumps, quick: true), true),
        new(Rule("windows.delivery-optimization", CleanCategory.DeliveryOptimization, quick: true), true),
        new(Rule("windows.servicing-logs", CleanCategory.LogFiles, quick: true), false),
        new(Rule("browser.firefox.cache", CleanCategory.BrowserCache, Firefox, quick: true), true),
        new(Rule("browser.edge.cache", CleanCategory.BrowserCache, Edge, quick: true), true),
        new(Rule("browser.edge.history", CleanCategory.BrowserHistory, Edge), false),
        new(Rule("browser.edge.cookies", CleanCategory.BrowserCookies, Edge), false),
        new(Rule("browser.brave.cache", CleanCategory.BrowserCache, Brave, quick: true), false),
    ];

    [Theory]
    [InlineData("brave", "Brave", "Br")]
    [InlineData("edge", "Microsoft Edge", "Ed")]
    [InlineData("chrome", "Google Chrome", "Ch")]
    [InlineData("firefox", "Mozilla Firefox", "Ff")]
    [InlineData("opera", "Opera", "Op")]
    [InlineData("vivaldi", "Vivaldi", "Vv")]
    public void Known_browsers_wear_a_two_letter_monogram_in_their_own_colour(string id, string name, string monogram)
    {
        BrandBadge badge = BrandBadge.ForBrowser(Browser(id, name));

        Assert.Equal(monogram, badge.Monogram);
        Assert.True(badge.IsMonogram);
        Assert.Empty(badge.Glyph);
        Assert.Matches("^#[0-9A-F]{6}$", badge.AccentHex);
        Assert.Equal(BrandBadge.ParseColor(badge.AccentHex), badge.Accent);
        Assert.Equal(byte.MaxValue, badge.Accent.A);
    }

    [Fact]
    public void Each_known_browser_has_a_distinct_badge()
    {
        string[] ids = ["brave", "edge", "chrome", "firefox", "opera", "opera-gx", "vivaldi", "librewolf"];
        BrandBadge[] badges = [.. ids.Select(id => BrandBadge.ForBrowser(Browser(id, id)))];

        Assert.Equal(ids.Length, badges.Select(b => b.Monogram).Distinct().Count());
        Assert.Equal(ids.Length, badges.Select(b => b.AccentHex).Distinct().Count());
    }

    [Theory]
    [InlineData("Pale Moon", "Pa")]
    [InlineData("  zen browser", "Ze")]
    [InlineData("X", "X")]
    [InlineData("--", "?")]
    public void An_unknown_browser_gets_a_monogram_from_its_name(string name, string expected) =>
        Assert.Equal(expected, BrandBadge.MonogramOf(name));

    [Fact]
    public void An_unknown_browser_keeps_the_same_colour_between_runs()
    {
        BrandBadge first = BrandBadge.ForBrowser(Browser("pale-moon", "Pale Moon"));
        BrandBadge second = BrandBadge.ForBrowser(Browser("pale-moon", "Pale Moon"));

        Assert.Equal("Pa", first.Monogram);
        Assert.Equal(first.AccentHex, second.AccentHex);
    }

    [Fact]
    public void Colours_parse_from_hex_and_reject_anything_else()
    {
        Windows.UI.Color color = BrandBadge.ParseColor("#1A73E8");

        Assert.Equal((255, 0x1A, 0x73, 0xE8), (color.A, color.R, color.G, color.B));
        Assert.Throws<FormatException>(() => BrandBadge.ParseColor("#12345"));
        Assert.Throws<FormatException>(() => BrandBadge.ParseColor("#GGGGGG"));
    }

    [Fact]
    public void Every_system_category_has_its_own_vector_icon_title_and_colour()
    {
        BrandBadge[] badges = [.. RuleSections.SystemOrder.Select(BrandBadge.ForSection)];

        Assert.Equal(4, badges.Length);
        Assert.All(badges, b => Assert.False(b.IsMonogram));
        Assert.All(badges, b => Assert.Single(b.Glyph));
        Assert.Equal(4, badges.Select(b => b.Glyph).Distinct().Count());
        Assert.Equal(4, badges.Select(b => b.AccentHex).Distinct().Count());
        Assert.Equal(
            ["Windows Temporary & Caches", "Crash Dumps & Error Reports", "Windows Update & Delivery", "System & App Logs"],
            RuleSections.SystemOrder.Select(Strings.For(false).SectionTitle));
        Assert.Equal(4, RuleSections.SystemOrder.Select(Strings.For(true).SectionTitle).Distinct().Count());
    }

    [Fact]
    public void Groups_show_the_extracted_icon_first_then_the_badge()
    {
        IReadOnlyList<CleanGroupRow> groups = CleanGroups.Selective(Rows(), Strings.For(false));
        CleanGroupRow edge = groups.Single(g => g.Key == "browser.edge");
        CleanGroupRow logs = groups.Single(g => g.Key == nameof(RuleSection.Logs));

        Assert.Same(Edge, edge.Browser);
        Assert.False(edge.HasIcon);
        Assert.True(edge.ShowsMonogram);
        Assert.False(edge.ShowsGlyph);
        Assert.Equal("Ed", edge.Badge.Monogram);
        Assert.Null(logs.Browser);
        Assert.True(logs.ShowsGlyph);
        Assert.False(logs.ShowsMonogram);
        Assert.Equal(Strings.SectionGlyph(RuleSection.Logs), logs.Glyph);
    }

    [Fact]
    public void Group_headers_count_ticked_rules_out_of_all_rules()
    {
        CleanGroupRow edge = CleanGroups.Selective(Rows(), Strings.For(false)).Single(g => g.Key == "browser.edge");
        var changed = new List<string?>();
        edge.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.Equal("1/3 rules", edge.RuleTally);
        edge.Rows[1].IsChecked = true;
        Assert.Equal("2/3 rules", edge.RuleTally);
        Assert.Contains(nameof(CleanGroupRow.RuleTally), changed);
        edge.IsChecked = true;
        Assert.Equal(3, edge.CheckedCount);
        Assert.Equal("3/3 aturan", Strings.For(true).RuleTally(edge.CheckedCount, edge.Rows.Count));
    }

    [Fact]
    public void Installed_browsers_come_first_and_uninstalled_ones_are_flagged()
    {
        IReadOnlyList<CleanGroupRow> groups = CleanGroups.Selective(Rows(), Strings.For(false), b => b.Id != "brave");

        Assert.Equal(
            ["TemporaryAndCaches", "CrashesAndReports", "UpdateAndDelivery", "Logs", "browser.edge", "browser.firefox", "browser.brave"],
            groups.Select(g => g.Key));
        CleanGroupRow brave = groups[^1];
        Assert.False(brave.IsInstalled);
        Assert.True(brave.ShowsNotInstalled);
        Assert.Equal("Br", brave.Badge.Monogram);
        Assert.All(groups.Take(6), g => Assert.True(g.IsInstalled));
    }

    [Fact]
    public void Quick_scan_groups_use_the_same_categories_and_brands()
    {
        IReadOnlyList<CleanGroupRow> groups = CleanGroups.Quick([.. Rows().Where(r => r.Rule.Quick)], Strings.For(false));

        Assert.Equal(
            ["TemporaryAndCaches", "CrashesAndReports", "UpdateAndDelivery", "Logs", "browser.brave", "browser.edge", "browser.firefox"],
            groups.Select(g => g.Key));
        Assert.All(groups, g => Assert.True(g.OnlyReady));
        Assert.All(groups, g => Assert.False(g.IsExpanded));
        Assert.All(groups, g => Assert.Equal(g.IsBrowser, g.Badge.IsMonogram));
    }

    [Fact]
    public async Task Browser_icons_are_looked_up_once_per_session()
    {
        int finds = 0;
        int extracts = 0;
        var resolver = new CleanBrandIconResolver(
            b =>
            {
                Interlocked.Increment(ref finds);
                return b.Id == "edge" ? @"C:\Apps\msedge.exe" : null;
            },
            program =>
            {
                Interlocked.Increment(ref extracts);
                return Task.FromResult<string?>(null);
            },
            NullLogger.Instance);

        Assert.Null(await resolver.FileAsync(Edge));
        Assert.Null(await resolver.FileAsync(Edge));
        Assert.Null(await resolver.FileAsync(Firefox));
        Assert.Equal((2, 1), (finds, extracts));

        CleanGroupRow edge = CleanGroups.Selective(Rows(), Strings.For(false)).Single(g => g.Key == "browser.edge");
        await resolver.ApplyAsync(edge);
        await resolver.ApplyAsync(CleanGroups.Selective(Rows(), Strings.For(false))[0]);
        Assert.Null(edge.Icon);
        Assert.True(edge.ShowsMonogram);
        Assert.Equal((2, 1), (finds, extracts));
    }

    [Fact]
    public async Task A_failed_icon_lookup_falls_back_to_the_badge()
    {
        var resolver = new CleanBrandIconResolver(_ => throw new IOException("denied"), _ => Task.FromResult<string?>(null), NullLogger.Instance);

        Assert.Null(await resolver.FileAsync(Brave));
    }

    [Theory]
    [InlineData("QuickScanPage.xaml", "QuickGroupTemplate", "QuickRuleTemplate")]
    [InlineData("SelectiveCleanPage.xaml", "SelectiveGroupTemplate", "SelectiveRuleTemplate")]
    public void Both_pages_group_rules_in_animated_folds_with_a_brand_header(string page, string groupTemplate, string ruleTemplate)
    {
        string xaml = Repo.Read("src", "Niskala.UI", "Views", page);
        int start = xaml.IndexOf($"x:Key=\"{groupTemplate}\"", StringComparison.Ordinal);
        Assert.True(start > 0, groupTemplate);
        string template = xaml[start..xaml.IndexOf("</DataTemplate>", start, StringComparison.Ordinal)];

        Assert.DoesNotContain("<Expander", template, StringComparison.Ordinal);
        Assert.Contains("<Border x:Name=\"BrandGroup\" Style=\"{StaticResource FoldGroupStyle}\"", template, StringComparison.Ordinal);
        string header = template[template.IndexOf("x:Name=\"GroupHeader\"", StringComparison.Ordinal)..template.IndexOf("x:Name=\"GroupBody\"", StringComparison.Ordinal)];
        Assert.Contains("x:Name=\"GroupToggle\" Grid.Column=\"1\" Style=\"{StaticResource FoldHeaderStyle}\" Command=\"{x:Bind ToggleExpandedCommand}\"", header, StringComparison.Ordinal);
        Assert.Contains("<views:FoldChevron Grid.Column=\"3\" IsExpanded=\"{x:Bind IsExpanded, Mode=OneWay}\" />", header, StringComparison.Ordinal);
        Assert.Contains("<views:Accordion x:Name=\"GroupBody\" IsExpanded=\"{x:Bind IsExpanded, Mode=OneWay}\">", template, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"GroupCheck\" IsChecked=\"{x:Bind IsChecked, Mode=TwoWay}\"", header, StringComparison.Ordinal);
        Assert.Contains("<Image Source=\"{x:Bind Icon, Mode=OneWay}\"", header, StringComparison.Ordinal);
        Assert.Contains("services:Format.Visible(HasIcon)", header, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"MonogramBadge\"", header, StringComparison.Ordinal);
        Assert.Contains("{x:Bind Badge.Monogram}", header, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"CategoryBadge\"", header, StringComparison.Ordinal);
        Assert.Contains("{x:Bind Badge.Glyph}", header, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Count(header, "<SolidColorBrush Color=\"\\{x:Bind Badge.Accent\\}\" />"));
        Assert.Contains("{x:Bind Title}", header, StringComparison.Ordinal);
        Assert.Contains("{x:Bind RuleTally, Mode=OneWay}", header, StringComparison.Ordinal);
        Assert.Contains("{x:Bind Subtotal, Mode=OneWay}", header, StringComparison.Ordinal);
        Assert.Contains($"ItemTemplate=\"{{StaticResource {ruleTemplate}}}\"", template, StringComparison.Ordinal);
        Assert.Contains("ItemsSource=\"{x:Bind Files, Mode=OneWay}\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Selective_clean_has_a_switch_for_uninstalled_browsers_that_starts_off()
    {
        string xaml = Repo.Read("src", "Niskala.UI", "Views", "SelectiveCleanPage.xaml");
        int at = xaml.IndexOf("x:Name=\"ShowUninstalled\"", StringComparison.Ordinal);
        string toggle = xaml[xaml.LastIndexOf('<', at)..xaml.IndexOf("/>", at, StringComparison.Ordinal)];

        Assert.StartsWith("<ToggleSwitch", toggle, StringComparison.Ordinal);
        Assert.Contains("IsOn=\"{x:Bind ViewModel.ShowUninstalled, Mode=TwoWay}\"", toggle, StringComparison.Ordinal);
        Assert.Contains("ViewModel.S.ShowUninstalled", toggle, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"NotInstalledTag\"", xaml, StringComparison.Ordinal);
        Assert.Equal(("Show uninstalled browsers", "Tampilkan peramban yang tidak terpasang"), (Strings.For(false).ShowUninstalled, Strings.For(true).ShowUninstalled));
    }

    [Theory]
    [InlineData("QuickScanPage.xaml")]
    [InlineData("SelectiveCleanPage.xaml")]
    public void No_element_name_shadows_a_bound_property(string page)
    {
        string xaml = Repo.Read("src", "Niskala.UI", "Views", page);
        HashSet<string> names = [.. Regex.Matches(xaml, "x:Name=\"(\\w+)\"").Select(m => m.Groups[1].Value)];
        string[] paths = [.. Regex.Matches(xaml, "\\{x:Bind (\\w+)").Select(m => m.Groups[1].Value).Distinct()];

        Assert.DoesNotContain(paths, names.Contains);
    }

    [Fact]
    public void No_browser_logo_image_ships_in_the_repository()
    {
        string[] images = [".png", ".ico", ".svg", ".jpg", ".jpeg", ".gif", ".bmp", ".webp"];
        string[] brands = ["brave", "edge", "chrome", "firefox", "opera", "vivaldi", "librewolf", "mozilla", "google"];
        string[] folders = [.. new[] { "src", "assets", "installer", "rules", "docs" }.Select(f => Path.Combine(Repo.Root, f)).Where(Directory.Exists)];

        string[] logos =
        [
            .. folders
                .SelectMany(f => Directory.EnumerateFiles(f, "*", SearchOption.AllDirectories))
                .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                    && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                .Where(f => images.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .Where(f => brands.Any(b => Path.GetFileName(f).Contains(b, StringComparison.OrdinalIgnoreCase))),
        ];

        Assert.Empty(logos);
    }
}

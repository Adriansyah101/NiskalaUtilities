using Niskala.Cleaner;
using Niskala.Cleaner.Registry;
using Niskala.Cleaner.Rules;
using Niskala.Cleaner.Scanning;
using Niskala.Core.Models;
using Niskala.Optimizer.Resources;
using Niskala.Scanner.Leftovers;
using Niskala.UI.Services;
using Niskala.UI.ViewModels;

namespace Niskala.UI.Tests;

public sealed class CleaningPagesTests
{
    private static readonly BrowserDefinition Edge = Browser("edge", "Microsoft Edge");
    private static readonly BrowserDefinition Firefox = Browser("firefox", "Mozilla Firefox");

    private static BrowserDefinition Browser(string id, string name) => new()
    {
        Id = id,
        Name = name,
        Engine = BrowserEngine.Chromium,
        UserData = [new LocationDefinition { Root = CleanRoot.LocalAppData, Path = name }],
    };

    private static CleanRule Rule(string id, CleanCategory category, BrowserDefinition? browser = null, bool quick = false, string? en = null) => new()
    {
        Id = id,
        Category = category,
        Name = new LocalizedText { En = en ?? id, Id = en ?? id },
        Description = new LocalizedText { En = $"About {id}", Id = $"Tentang {id}" },
        Quick = quick,
        Browser = browser,
        ProfileMarker = browser is null ? null : "Preferences",
    };

    private static RulePreview Found(CleanRule rule, int files, long each = 100) =>
        new(rule) { Files = [.. Enumerable.Range(0, files).Select(i => new CleanFile($@"C:\Temp\{rule.Id}\f{i:D3}.tmp", each + i))], Bytes = Enumerable.Range(0, files).Sum(i => each + i) };

    private static CleanRuleRow[] Catalog() =>
    [
        new(Rule("windows.user-temp", CleanCategory.TemporaryFiles, quick: true, en: "Temporary files"), true),
        new(Rule("windows.thumbnail-cache", CleanCategory.ThumbnailCache, quick: true), true),
        new(Rule("windows.crash-dumps", CleanCategory.CrashDumps, quick: true), true),
        new(Rule("windows.error-reports", CleanCategory.ErrorReports), false),
        new(Rule("windows.delivery-optimization", CleanCategory.DeliveryOptimization, quick: true), true),
        new(Rule("browser.edge.cache", CleanCategory.BrowserCache, Edge, quick: true, en: "Cache"), true),
        new(Rule("browser.edge.history", CleanCategory.BrowserHistory, Edge, en: "History"), false),
        new(Rule("browser.edge.cookies", CleanCategory.BrowserCookies, Edge, en: "Cookies"), false),
        new(Rule("browser.firefox.cache", CleanCategory.BrowserCache, Firefox, quick: true, en: "Cache"), true),
        new(Rule("browser.firefox.sessions", CleanCategory.BrowserSessions, Firefox, en: "Open tabs and sessions"), false),
    ];

    [Fact]
    public void Selective_groups_follow_system_sections_then_each_detected_browser()
    {
        IReadOnlyList<CleanGroupRow> groups = CleanGroups.Selective(Catalog(), Strings.For(false));

        Assert.Equal(["TemporaryAndCaches", "CrashesAndReports", "UpdateAndDelivery", "browser.edge", "browser.firefox"], groups.Select(g => g.Key));
        Assert.Equal(["Windows Temporary & Caches", "Crash Dumps & Error Reports", "Windows Update & Delivery", "Microsoft Edge", "Mozilla Firefox"], groups.Select(g => g.Title));
        Assert.Equal([2, 2, 1, 3, 2], groups.Select(g => g.Rows.Count));
        Assert.All(groups, g => Assert.False(g.OnlyReady));
        Assert.All(groups, g => Assert.False(g.IsExpanded));
        Assert.Equal(
            ["Berkas Sementara & Cache Windows", "Crash Dump & Laporan Galat", "Windows Update & Delivery Optimization"],
            CleanGroups.Selective(Catalog(), Strings.For(true)).Take(3).Select(g => g.Title));
    }

    [Fact]
    public void Quick_scan_findings_split_into_system_categories_and_browser_brands()
    {
        CleanRuleRow[] rows = [.. Catalog().Where(r => r.Rule.Quick)];
        rows[0].Preview = Found(rows[0].Rule, 3);
        rows[4].Preview = Found(rows[4].Rule, 2, 1000);

        IReadOnlyList<CleanGroupRow> groups = CleanGroups.Quick(rows, Strings.For(false));

        Assert.Equal(["TemporaryAndCaches", "CrashesAndReports", "UpdateAndDelivery", "browser.edge", "browser.firefox"], groups.Select(g => g.Key));
        Assert.Equal([false, false, false, true, true], groups.Select(g => g.IsBrowser));
        Assert.Equal([2, 1, 1, 1, 1], groups.Select(g => g.Rows.Count));
        Assert.Equal((303L, 3), (groups[0].Bytes, groups[0].Files));
        Assert.Equal((2001L, 2), (groups[3].Bytes, groups[3].Files));
        Assert.All(groups, g => Assert.True(g.OnlyReady));
        Assert.All(groups, g => Assert.True(g.IsInstalled));
        Assert.Equal(Strings.Current.GroupSubtotal(303, 3, scanned: true), groups[0].Subtotal);
    }

    [Fact]
    public void A_category_checkbox_is_three_state_and_sets_every_rule_in_it()
    {
        CleanGroupRow edge = CleanGroups.Selective(Catalog(), Strings.For(false)).Single(g => g.Key == "browser.edge");

        Assert.Null(edge.IsChecked);
        edge.IsChecked = true;
        Assert.All(edge.Rows, r => Assert.True(r.IsChecked));
        Assert.True(edge.IsChecked);
        edge.Rows[0].IsChecked = false;
        Assert.Null(edge.IsChecked);
        edge.IsChecked = false;
        Assert.All(edge.Rows, r => Assert.False(r.IsChecked));
        Assert.False(edge.IsChecked);
        edge.IsChecked = null;
        Assert.False(edge.IsChecked);
    }

    [Fact]
    public void A_quick_scan_group_only_ticks_rules_that_found_something()
    {
        CleanRuleRow[] rows = [.. Catalog().Where(r => r.Rule.Group == RuleGroup.System)];
        rows[0].Preview = Found(rows[0].Rule, 2);
        rows[1].Preview = new RulePreview(rows[1].Rule);
        CleanGroupRow system = CleanGroups.Quick(rows, Strings.For(false))[0];

        system.IsChecked = false;
        Assert.False(rows[0].IsChecked);
        Assert.True(rows[2].IsChecked);
        system.IsChecked = true;
        Assert.True(rows[0].IsChecked);
        Assert.True(system.CanCheck);
        Assert.False(CleanGroups.Quick([rows[1]], Strings.For(false))[0].CanCheck);
    }

    [Theory]
    [InlineData(RuleFilter.All, 10)]
    [InlineData(RuleFilter.WithFindings, 2)]
    [InlineData(RuleFilter.Selected, 5)]
    [InlineData(RuleFilter.System, 5)]
    [InlineData(RuleFilter.Browsers, 5)]
    public void Filter_chips_narrow_the_rule_list(RuleFilter filter, int expected)
    {
        CleanRuleRow[] rows = Catalog();
        rows[0].Preview = Found(rows[0].Rule, 1);
        rows[6].Preview = Found(rows[6].Rule, 1);
        rows[2].IsChecked = false;
        rows[4].IsChecked = false;
        rows[6].IsChecked = true;

        Assert.Equal(expected, rows.Count(r => RuleFilters.Matches(r, filter, null)));
    }

    [Theory]
    [InlineData("cache", 4)]
    [InlineData("CACHE", 4)]
    [InlineData("firefox", 2)]
    [InlineData("temporary", 2)]
    [InlineData("crash", 2)]
    [InlineData("   ", 10)]
    [InlineData("zzz", 0)]
    public void Search_matches_names_descriptions_and_section_titles(string query, int expected) =>
        Assert.Equal(expected, Catalog().Count(r => RuleFilters.Matches(r, RuleFilter.All, query)));

    [Fact]
    public void Search_and_filter_combine_and_groups_report_what_is_left()
    {
        IReadOnlyList<CleanGroupRow> groups = CleanGroups.Selective(Catalog(), Strings.For(false));

        foreach (CleanGroupRow group in groups)
        {
            group.Show(r => RuleFilters.Matches(r, RuleFilter.Browsers, "cache"));
        }

        Assert.Equal(["browser.edge", "browser.firefox"], groups.Where(g => g.HasVisible).Select(g => g.Key));
        Assert.All(groups.Where(g => g.HasVisible), g => Assert.Single(g.Visible));
        Assert.Equal(3, groups.Single(g => g.Key == "browser.edge").Rows.Count);
    }

    [Fact]
    public void Presets_pick_the_quick_set_the_safe_caches_or_nothing()
    {
        CleanRuleRow[] rows = Catalog();

        Assert.Equal(6, rows.Count(r => RuleFilters.Wants(r.Rule, RulePreset.QuickScan)));
        Assert.Equal(
            ["windows.user-temp", "windows.thumbnail-cache", "windows.crash-dumps", "windows.error-reports", "windows.delivery-optimization", "browser.edge.cache", "browser.firefox.cache"],
            rows.Where(r => RuleFilters.Wants(r.Rule, RulePreset.SafeCaches)).Select(r => r.Rule.Id));
        Assert.DoesNotContain(rows, r => RuleFilters.Wants(r.Rule, RulePreset.None));
        Assert.All(rows.Where(r => RuleFilters.Wants(r.Rule, RulePreset.SafeCaches)), r => Assert.False(r.HasTrace));
    }

    [Theory]
    [InlineData(CleanCategory.BrowserHistory, "Erases history", "Menghapus riwayat")]
    [InlineData(CleanCategory.BrowserCookies, "Signs you out", "Mengeluarkan akun")]
    [InlineData(CleanCategory.BrowserSessions, "Closes saved tabs", "Menutup tab tersimpan")]
    [InlineData(CleanCategory.BrowserForms, "Erases history", "Menghapus riwayat")]
    public void History_and_sign_in_rules_carry_a_distinct_badge(CleanCategory category, string en, string id)
    {
        var row = new CleanRuleRow(Rule("r", category, Edge), false);

        Assert.True(row.HasTrace);
        Assert.Equal(en, Strings.For(false).TraceBadge(row.Trace));
        Assert.Equal(id, Strings.For(true).TraceBadge(row.Trace));
        Assert.Empty(Strings.For(false).TraceBadge(PersonalTrace.None));
        Assert.False(new CleanRuleRow(Rule("c", CleanCategory.BrowserCache, Edge), false).HasTrace);
    }

    [Fact]
    public void The_selection_bar_counts_chosen_rules_found_files_and_bytes()
    {
        CleanRuleRow[] rows = Catalog();
        Assert.Equal(new CleanSelection(6, 0, 0, 0, 0), CleanSelection.Of(rows));
        Assert.False(CleanSelection.Of(rows).CanClean);

        rows[0].Preview = Found(rows[0].Rule, 3);
        rows[1].Preview = new RulePreview(rows[1].Rule);
        rows[3].Preview = Found(rows[3].Rule, 9);
        CleanSelection selection = CleanSelection.Of(rows);

        Assert.Equal(new CleanSelection(6, 3, 303, 2, 1), selection);
        Assert.True(selection.CanClean);
        Assert.Equal("6 rules selected · 3 files found · 303 B to free", Strings.For(false).SelectionBar(selection));
        Assert.StartsWith("6 aturan dipilih · 3 berkas ditemukan · ", Strings.For(true).SelectionBar(selection), StringComparison.Ordinal);
        Assert.Equal("1 rule selected · scan to measure", Strings.For(false).SelectionBar(new CleanSelection(1, 0, 0, 0, 0)));
    }

    [Fact]
    public void A_rule_row_expands_to_its_largest_files_and_counts_the_rest()
    {
        var row = new CleanRuleRow(Rule("t", CleanCategory.TemporaryFiles), true);
        row.ToggleExpandedCommand.Execute(null);
        Assert.False(row.IsExpanded);
        Assert.Empty(row.Files);

        row.Preview = Found(row.Rule, 20);
        Assert.Empty(row.Files);
        row.ToggleExpandedCommand.Execute(null);

        Assert.True(row.IsExpanded);
        Assert.Equal(CleanRuleRow.PreviewLimit, row.Files.Count);
        Assert.Equal("f019.tmp", row.Files[0].Name);
        Assert.Equal(@"C:\Temp\t", row.Files[0].Folder);
        Assert.Equal(8, row.Hidden);
        Assert.True(row.HasMore);
        Assert.Equal(Strings.Current.MoreFiles(8), row.MoreText);

        row.ToggleExpandedCommand.Execute(null);
        Assert.False(row.IsExpanded);
        Assert.Equal(CleanRuleRow.PreviewLimit, row.Files.Count);

        row.Preview = new RulePreview(row.Rule);
        Assert.False(row.IsExpanded);
        Assert.Empty(row.Files);
    }

    [Theory]
    [InlineData(false, "Microsoft Edge is still running, so its profile was skipped. Close it, then rescan.")]
    [InlineData(true, "Microsoft Edge masih berjalan, jadi profilnya dilewati. Tutup peramban itu, lalu pindai ulang.")]
    public void The_locked_banner_names_the_open_browser(bool indonesian, string expected) =>
        Assert.Equal(expected, Strings.For(indonesian).BrowsersStillOpen(["Microsoft Edge"]));

    [Fact]
    public void The_locked_banner_joins_several_browsers_and_is_empty_without_any()
    {
        Assert.Empty(Strings.For(false).BrowsersStillOpen([]));
        Assert.StartsWith("Brave and Opera are still running", Strings.For(false).BrowsersStillOpen(["Brave", "Opera"]), StringComparison.Ordinal);
        Assert.StartsWith("Brave, Opera dan Vivaldi masih berjalan", Strings.For(true).BrowsersStillOpen(["Brave", "Opera", "Vivaldi"]), StringComparison.Ordinal);
        Assert.Equal("Rescan", Strings.For(false).Rescan);
        Assert.Equal("Pindai ulang", Strings.For(true).Rescan);
    }

    [Theory]
    [InlineData(BootImpact.High, "High", "Tinggi", true)]
    [InlineData(BootImpact.Medium, "Medium", "Sedang", false)]
    public void Heavy_startup_items_show_an_impact_badge_and_program_size(BootImpact impact, string en, string id, bool high)
    {
        var hindrance = new StartupHindrance("x", "Tray", nameof(ResourceKind.RunEntry), impact, "Acme") { Program = @"C:\Apps\tray.exe", ProgramBytes = 3 * 1024 * 1024 };

        Assert.Equal(en, Strings.For(false).ImpactBadge(hindrance.Impact));
        Assert.Equal(id, Strings.For(true).ImpactBadge(hindrance.Impact));
        Assert.Equal(high, HindranceText.IsHigh(hindrance));
        Assert.Equal("Acme · RunEntry", HindranceText.Detail(hindrance));
        Assert.Equal("Program 3 MB", Strings.For(false).ProgramSize(hindrance.ProgramBytes));
        Assert.Equal("Program size unknown", Strings.For(false).ProgramSize(null));
    }

    [Theory]
    [InlineData(nameof(ResourceKind.RunEntry), 0)]
    [InlineData(nameof(ResourceKind.StartupFolder), 0)]
    [InlineData(nameof(ResourceKind.Service), 1)]
    [InlineData(nameof(ResourceKind.ScheduledTask), 2)]
    [InlineData("Unknown", 0)]
    public void Open_in_resource_control_picks_the_matching_tab(string source, int tab)
    {
        Assert.Equal(tab, HindranceText.ResourceTab(new StartupHindrance("x", "X", source, BootImpact.High, null)));
        Assert.Equal(3, ResourcesViewModel.TabOf(ResourceKind.ContextMenu));
    }

    [Fact]
    public void The_startup_panel_explains_itself_before_and_after_a_scan()
    {
        Assert.Equal("Disable", Strings.For(false).Disable);
        Assert.Equal("Nonaktifkan", Strings.For(true).Disable);
        Assert.Equal("Open in Resource Control", Strings.For(false).OpenInResourceControl);
        Assert.Equal("Buka di Kendali Kinerja", Strings.For(true).OpenInResourceControl);
        Assert.NotEqual(Strings.For(false).StartupIdle, Strings.For(false).StartupNone);
    }

    [Fact]
    public void Registry_integrity_offers_the_five_checks_in_order()
    {
        Assert.Equal(
            [IntegrityIssueKind.FileAssociation, IntegrityIssueKind.SharedDll, IntegrityIssueKind.ComRegistration, IntegrityIssueKind.FirewallRule, IntegrityIssueKind.ServicePath],
            RegistryIntegrityScanner.AllKinds);
        Assert.Equal(
            ["File associations", "Shared DLLs", "COM classes", "Firewall rules", "Service paths"],
            RegistryIntegrityScanner.AllKinds.Select(Strings.For(false).CheckTitle));
        Assert.Equal(
            ["Asosiasi berkas", "DLL bersama", "Kelas COM", "Aturan firewall", "Jalur layanan"],
            RegistryIntegrityScanner.AllKinds.Select(Strings.For(true).CheckTitle));
    }

    [Fact]
    public void A_check_card_counts_its_findings_and_hides_them_when_switched_off()
    {
        var card = new IntegrityCategory(IntegrityIssueKind.SharedDll);
        Assert.Equal(Strings.Current.FindingCount(null), card.CountText);
        Assert.False(card.ShowsRows);

        var a = new IssueRow(Dll("a.dll"));
        var b = new IssueRow(Dll("b.dll"));
        card.Fill([a, b]);
        Assert.Equal(2, card.Found);
        Assert.True(card.ShowsRows);
        Assert.Equal(Strings.Current.FindingCount(2), card.CountText);

        card.IsOn = false;
        Assert.False(card.ShowsRows);
        Assert.Empty(card.Active);
        Assert.Equal(Strings.Current.CheckOff, card.CountText);

        card.IsOn = true;
        Assert.True(card.Remove(a));
        Assert.False(card.Remove(a));
        Assert.Equal(1, card.Found);
        card.Reset();
        Assert.Null(card.Found);
        Assert.Empty(card.Rows);
    }

    [Theory]
    [InlineData(null, "Not scanned yet")]
    [InlineData(0, "No findings")]
    [InlineData(1, "1 finding")]
    [InlineData(12, "12 findings")]
    public void Finding_counts_read_naturally(int? count, string expected) =>
        Assert.Equal(expected, Strings.For(false).FindingCount(count));

    [Fact]
    public void An_issue_shows_its_key_path_and_missing_target_with_matching_actions()
    {
        var dll = new IssueRow(Dll("gone.dll"));
        var rule = new IssueRow(new IntegrityIssue(IntegrityIssueKind.FirewallRule, LeftoverKind.FirewallRule, "Old (TCP-In)", null, @"C:\Old\app.exe", "gone"));

        Assert.Equal(Strings.Current.KeyPathLabel, dll.PathLabel);
        Assert.Equal(Strings.Current.RuleNameLabel, rule.PathLabel);
        Assert.Equal(Strings.Current.MissingTargetLabel, dll.TargetLabel);
        Assert.Equal(@"C:\Old\gone.dll", dll.Target);
        Assert.True(dll.CanOpenInEditor);
        Assert.Equal(@"Computer\HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\SharedDLLs", dll.EditorKey);
        Assert.False(rule.CanOpenInEditor);
        Assert.Equal("Old (TCP-In)", rule.CopyText);
        dll.CopyPathCommand.Execute(null);
        dll.IgnoreCommand.Execute(null);
    }

    [Fact]
    public void The_registry_action_labels_are_localized()
    {
        Strings en = Strings.For(false);
        Strings id = Strings.For(true);

        Assert.Equal(["Copy registry path", "Open in Registry Editor", "Ignore entry"], [en.CopyRegistryPath, en.OpenInRegistryEditor, en.IgnoreEntry]);
        Assert.Equal(["Salin jalur registri", "Buka di Registry Editor", "Abaikan entri"], [id.CopyRegistryPath, id.OpenInRegistryEditor, id.IgnoreEntry]);
        Assert.Equal(["Key / value", "Missing target"], [en.KeyPathLabel, en.MissingTargetLabel]);
        Assert.Equal("3 entries ignored", en.IgnoredCount(3));
        Assert.Equal("1 entri diabaikan", id.IgnoredCount(1));
    }

    [Theory]
    [InlineData("QuickScanPage.xaml", "CleanButton", "ViewModel.CanClean")]
    [InlineData("SelectiveCleanPage.xaml", "CleanButton", "ViewModel.CanClean")]
    [InlineData("RegistryIntegrityPage.xaml", "FixButton", "ViewModel.CanFix")]
    public void Scan_is_the_accent_button_until_something_is_ready_to_clean(string page, string action, string enabled)
    {
        string xaml = Repo.Read("src", "Niskala.UI", "Views", page);
        string primary = Element(xaml, "x:Name=\"ScanPrimary\"");
        string plain = Element(xaml, "x:Name=\"ScanPlain\"");
        string act = Element(xaml, $"x:Name=\"{action}\"");

        Assert.Contains("AccentButtonStyle", primary, StringComparison.Ordinal);
        Assert.Contains("services:Format.Visible(ViewModel.ScanIsPrimary)", primary, StringComparison.Ordinal);
        Assert.DoesNotContain("AccentButtonStyle", plain, StringComparison.Ordinal);
        Assert.Contains("services:Format.Collapsed(ViewModel.ScanIsPrimary)", plain, StringComparison.Ordinal);
        Assert.Contains($"IsEnabled=\"{{x:Bind {enabled}, Mode=OneWay}}\"", act, StringComparison.Ordinal);
        Assert.Contains("ViewModel.ScanCommand", primary + plain, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("QuickScanPage.xaml")]
    [InlineData("SelectiveCleanPage.xaml")]
    public void A_locked_browser_banner_offers_a_rescan(string page)
    {
        string xaml = Repo.Read("src", "Niskala.UI", "Views", page);
        int banner = xaml.IndexOf("x:Name=\"LockedBanner\"", StringComparison.Ordinal);
        string block = xaml[banner..xaml.IndexOf("</InfoBar>", banner, StringComparison.Ordinal)];

        Assert.Contains("Severity=\"Informational\"", block, StringComparison.Ordinal);
        Assert.Contains("ViewModel.Locked", block, StringComparison.Ordinal);
        Assert.Contains("<InfoBar.ActionButton>", block, StringComparison.Ordinal);
        Assert.Contains("ViewModel.S.Rescan", block, StringComparison.Ordinal);
        Assert.Contains("Command=\"{x:Bind ViewModel.ScanCommand}\"", block, StringComparison.Ordinal);
    }

    [Fact]
    public void Quick_scan_lists_grouped_findings_and_an_actionable_startup_panel()
    {
        string xaml = Repo.Read("src", "Niskala.UI", "Views", "QuickScanPage.xaml");

        Assert.Contains("x:Name=\"SystemGroups\" ItemsSource=\"{x:Bind ViewModel.SystemGroups}\" ItemTemplate=\"{StaticResource QuickGroupTemplate}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"BrowserGroups\" ItemsSource=\"{x:Bind ViewModel.BrowserGroups}\" ItemTemplate=\"{StaticResource QuickGroupTemplate}\"", xaml, StringComparison.Ordinal);
        Assert.True(xaml.IndexOf("ViewModel.S.SystemJunk", StringComparison.Ordinal) < xaml.IndexOf("x:Name=\"SystemGroups\"", StringComparison.Ordinal));
        Assert.True(xaml.IndexOf("ViewModel.S.BrowserCaches", StringComparison.Ordinal) < xaml.IndexOf("x:Name=\"BrowserGroups\"", StringComparison.Ordinal));
        Assert.Contains("x:DataType=\"vm:CleanGroupRow\"", xaml, StringComparison.Ordinal);
        Assert.Contains("{x:Bind Subtotal, Mode=OneWay}", xaml, StringComparison.Ordinal);
        Assert.Contains("ItemsSource=\"{x:Bind Files, Mode=OneWay}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("ToggleExpandedCommand", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"HighBadge\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"MediumBadge\"", xaml, StringComparison.Ordinal);
        Assert.Contains("{x:Bind SizeText}", xaml, StringComparison.Ordinal);
        Assert.Contains("Strings.Current.Disable", xaml, StringComparison.Ordinal);
        Assert.Contains("OpenInResourcesCommand", xaml, StringComparison.Ordinal);
        Assert.Contains("ViewModel.StartupEmpty", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Selective_clean_has_search_chips_presets_and_a_pinned_summary()
    {
        string xaml = Repo.Read("src", "Niskala.UI", "Views", "SelectiveCleanPage.xaml");

        Assert.Contains("Text=\"{x:Bind ViewModel.Search, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}\"", xaml, StringComparison.Ordinal);
        string[] tags = [.. System.Text.RegularExpressions.Regex.Matches(xaml, "Tag=\"(\\w+)\" Click=\"OnChipClick\"").Select(m => m.Groups[1].Value)];
        Assert.Equal(Enum.GetNames<RuleFilter>(), tags);
        Assert.All(tags, t => Assert.True(Enum.TryParse(t, out RuleFilter _)));

        string presets = Element(xaml, "x:Name=\"Presets\"", "</StackPanel>");
        int safe = presets.IndexOf("SelectSafeCommand", StringComparison.Ordinal);
        int quick = presets.IndexOf("SelectQuickCommand", StringComparison.Ordinal);
        int none = presets.IndexOf("SelectNoneCommand", StringComparison.Ordinal);
        Assert.True(safe > 0 && safe < quick && quick < none);

        Assert.Contains("IsChecked=\"{x:Bind IsChecked, Mode=TwoWay}\" IsEnabled=\"{x:Bind CanCheck, Mode=OneWay}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"TraceTag\"", xaml, StringComparison.Ordinal);
        int list = xaml.IndexOf("x:Name=\"RuleGroups\"", StringComparison.Ordinal);
        int bar = xaml.IndexOf("x:Name=\"SelectionBar\" Grid.Row=\"5\"", StringComparison.Ordinal);
        Assert.True(list > 0 && bar > list);
        Assert.DoesNotContain("<ScrollViewer", xaml[bar..], StringComparison.Ordinal);
        Assert.Contains("ViewModel.SelectionText", xaml[bar..], StringComparison.Ordinal);
    }

    [Fact]
    public void Registry_integrity_has_check_cards_grouped_results_and_entry_actions()
    {
        string xaml = Repo.Read("src", "Niskala.UI", "Views", "RegistryIntegrityPage.xaml");

        string cards = Element(xaml, "x:Name=\"CheckCards\"", "</ItemsRepeater>");
        Assert.Contains("ItemsSource=\"{x:Bind ViewModel.Categories}\"", cards, StringComparison.Ordinal);
        Assert.Contains("MaximumRowsOrColumns=\"5\"", cards, StringComparison.Ordinal);
        Assert.Contains("<ToggleSwitch", cards, StringComparison.Ordinal);
        Assert.Contains("IsOn=\"{x:Bind IsOn, Mode=TwoWay}\"", cards, StringComparison.Ordinal);
        Assert.Contains("{x:Bind CountText, Mode=OneWay}", cards, StringComparison.Ordinal);

        Assert.Contains("x:Name=\"IssueGroups\" ItemsSource=\"{x:Bind ViewModel.Categories}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("services:Format.Visible(ShowsRows)", xaml, StringComparison.Ordinal);
        string paths = Element(xaml, "x:Name=\"IssuePaths\"", "</Grid>");
        Assert.Contains("{x:Bind PathLabel}", paths, StringComparison.Ordinal);
        Assert.Contains("{x:Bind Place}", paths, StringComparison.Ordinal);
        Assert.Contains("{x:Bind TargetLabel}", paths, StringComparison.Ordinal);
        Assert.Contains("{x:Bind Target}", paths, StringComparison.Ordinal);

        string menu = Element(xaml, "<MenuFlyout", "</MenuFlyout>");
        Assert.Equal(
            ["CopyPathCommand", "OpenInEditorCommand", "IgnoreCommand"],
            System.Text.RegularExpressions.Regex.Matches(menu, "Command=\"\\{x:Bind (\\w+)\\}\"").Select(m => m.Groups[1].Value));
        Assert.Contains("IsEnabled=\"{x:Bind CanOpenInEditor}\"", menu, StringComparison.Ordinal);
        Assert.Contains("ViewModel.ClearIgnoredCommand", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void The_resource_page_opens_on_the_tab_it_was_sent_to()
    {
        string xaml = Repo.Read("src", "Niskala.UI", "Views", "ResourceControlPage.xaml");
        string code = Repo.Read("src", "Niskala.UI", "Views", "ResourceControlPage.xaml.cs");

        Assert.DoesNotContain("IsSelected=\"True\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Tabs.SelectedItem = Tabs.Items[Math.Clamp(ViewModel.Tab, 0, Tabs.Items.Count - 1)];", code, StringComparison.Ordinal);
    }

    private static IntegrityIssue Dll(string name) => new(
        IntegrityIssueKind.SharedDll, LeftoverKind.RegistryValue, @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\SharedDLLs", $@"C:\Old\{name}", $@"C:\Old\{name}", "gone");

    private static string Element(string xaml, string marker, string end = "/>")
    {
        int at = xaml.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(at >= 0, marker);
        int start = xaml.LastIndexOf('<', at);
        return xaml[start..(xaml.IndexOf(end, at, StringComparison.Ordinal) + end.Length)];
    }
}

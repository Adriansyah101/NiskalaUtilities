using System.Text.RegularExpressions;
using Niskala.Optimizer.Drives;
using Niskala.UI.Services;
using Niskala.UI.ViewModels;

namespace Niskala.UI.Tests;

public sealed class DrivePickerTests
{
    private static string Page => Repo.Read("src", "Niskala.UI", "Views", "DriveOptimizerPage.xaml");

    private static DriveVolume Volume(MediaKind media, bool trim = true) =>
        new('D', "Data", "NTFS", 4096, 1_000_000, 4_096_000_000, 2_048_000_000, media, trim);

    private static DriveSummary Tight => new(1_000_000, 50_000, 10_000, 100, 400, 25, 40_000, 100, 9_800, 100, 2, 0, 0);

    [Theory]
    [InlineData(false, "Recommended", "Suitable", "Not advisable")]
    [InlineData(true, "Direkomendasikan", "Cocok", "Tidak disarankan")]
    public void Badges_have_their_names_in_both_languages(bool indonesian, string recommended, string suitable, string notAdvisable)
    {
        Strings s = Strings.For(indonesian);
        Assert.Equal([recommended, suitable, notAdvisable], [s.BadgeName(MethodBadge.Recommended), s.BadgeName(MethodBadge.Suitable), s.BadgeName(MethodBadge.NotAdvisable)]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_method_has_a_distinct_name_a_hint_and_every_note_a_sentence(bool indonesian)
    {
        Strings s = Strings.For(indonesian);
        Assert.Equal(4, StrategyPicker.Methods.Select(s.MethodName).Distinct().Count());
        Assert.All(StrategyPicker.Methods, m => Assert.False(string.IsNullOrWhiteSpace(s.MethodHint(m))));
        Assert.Equal(StrategyPicker.Methods.Count, StrategyPicker.Methods.Select(s.MethodHint).Distinct().Count());
        Assert.All(Enum.GetValues<MethodNote>().Where(n => n != MethodNote.None), n => Assert.EndsWith(".", s.MethodNoteText(n), StringComparison.Ordinal));
        Assert.Empty(s.MethodNoteText(MethodNote.None));
        Assert.Equal(indonesian ? "Pilih otomatis per drive" : "Auto-select per drive", s.PickerAuto);
    }

    [Fact]
    public void A_relocation_chosen_on_an_ssd_locks_the_button_with_a_warning()
    {
        Strings s = Strings.For(false);
        var quick = new MethodSelection(false, DriveMethod.Quick);

        string warning = DriveOptimizerViewModel.WarningFor(s, Volume(MediaKind.Ssd), null, quick);

        Assert.Equal(s.PickerLocked(MethodNote.SolidStateWear), warning);
        Assert.Contains("wears an SSD", warning, StringComparison.Ordinal);
        Assert.Contains("locked", warning, StringComparison.Ordinal);
        Assert.False(StrategyPicker.CanRun(DriveMethod.Quick, Volume(MediaKind.Ssd)));
        Assert.Equal("Quick Defrag", DriveOptimizerViewModel.PrimaryLabel(s, Volume(MediaKind.Ssd), null, quick));
    }

    [Fact]
    public void A_runnable_but_risky_choice_only_warns_and_safe_choices_say_nothing()
    {
        Strings s = Strings.For(false);

        Assert.Equal(s.PickerCaution(MethodNote.LimitedRoom), DriveOptimizerViewModel.WarningFor(s, Volume(MediaKind.Hdd), Tight, new MethodSelection(false, DriveMethod.FullZone)));
        Assert.Empty(DriveOptimizerViewModel.WarningFor(s, Volume(MediaKind.Ssd), null, MethodSelection.Automatic));
        Assert.Empty(DriveOptimizerViewModel.WarningFor(s, Volume(MediaKind.Hdd), Tight, MethodSelection.Automatic));
        Assert.Empty(DriveOptimizerViewModel.WarningFor(s, null, null, new MethodSelection(false, DriveMethod.Quick)));
        Assert.Empty(DriveOptimizerViewModel.WarningFor(s, Volume(MediaKind.Unknown), null, MethodSelection.Automatic));
    }

    [Theory]
    [InlineData(true, 7.4, true, 7)]
    [InlineData(false, 99, false, 50)]
    [InlineData(true, -2, true, 0)]
    [InlineData(true, double.NaN, true, 5)]
    public void The_schedule_rules_are_read_from_the_check_box_and_number_box(bool acOnly, double threshold, bool expectedAc, int expectedThreshold) =>
        Assert.Equal(new SchedulePolicy(expectedAc, expectedThreshold), DriveOptimizerViewModel.PolicyOf(acOnly, threshold));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_schedule_note_explains_the_battery_and_threshold_rules(bool indonesian)
    {
        Strings s = Strings.For(indonesian);
        string strict = s.SchedulePolicyText(SchedulePolicy.Default);
        string loose = s.SchedulePolicyText(new SchedulePolicy(false, 0));

        Assert.Contains("5%", strict, StringComparison.Ordinal);
        Assert.Contains(indonesian ? "baterai" : "battery", strict, StringComparison.Ordinal);
        Assert.NotEqual(strict, loose);
        Assert.DoesNotContain("0%", loose, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ReportSaveOutcome.Saved, "Report saved to")]
    [InlineData(ReportSaveOutcome.Refused, "does not write reports to")]
    [InlineData(ReportSaveOutcome.WrongExtension, ".html or .json")]
    [InlineData(ReportSaveOutcome.Failed, "could not be saved: disk full")]
    public void Every_save_outcome_has_a_message(ReportSaveOutcome outcome, string expected) =>
        Assert.Contains(expected, DriveOptimizerViewModel.ReportMessage(Strings.For(false), new ReportSaveResult(outcome, @"D:\r.html", Error: "disk full")), StringComparison.Ordinal);

    [Theory]
    [InlineData(false, "Niskala drive report D 2026-12-04")]
    [InlineData(true, "Laporan drive Niskala D 2026-12-04")]
    public void The_suggested_report_name_has_the_drive_and_the_date(bool indonesian, string expected) =>
        Assert.Equal(expected, Strings.For(indonesian).ReportFileName("D:", new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_report_labels_are_localized_and_name_every_cluster_state(bool indonesian)
    {
        Strings s = Strings.For(indonesian);
        ReportText text = s.ReportText;

        Assert.Equal(indonesian ? "id" : "en", text.Language);
        Assert.Equal(Enum.GetValues<ClusterState>().Length, Enum.GetValues<ClusterState>().Select(text.StateName).Distinct().Count());
        Assert.Equal(s.LegendFolder, text.StateName(ClusterState.Folder));
        Assert.Equal(s.LegendFolder, s.LegendName(ClusterState.Folder));
    }

    [Theory]
    [InlineData(false, ProbeState.Ready, true, true)]
    [InlineData(true, ProbeState.Ready, true, false)]
    [InlineData(false, ProbeState.Detecting, true, false)]
    [InlineData(false, ProbeState.Ready, false, false)]
    public void The_health_badge_shows_only_for_a_ready_idle_drive_with_a_warning(bool busy, ProbeState probe, bool warning, bool shown) =>
        Assert.Equal(shown, DriveRow.ShowsHealthBadge(busy, probe, warning));

    [Theory]
    [InlineData(false, "D: reports an S.M.A.R.T. warning")]
    [InlineData(true, "D: melaporkan peringatan S.M.A.R.T.")]
    public void The_health_banner_names_the_drive(bool indonesian, string start) =>
        Assert.StartsWith(start, Strings.For(indonesian).HealthBanner("D:", HealthWarning.PendingSectors), StringComparison.Ordinal);

    [Fact]
    public void The_table_layout_has_eleven_columns_after_the_check_box_with_fixed_widths()
    {
        Assert.Equal(12, DriveTableLayout.Count);
        Assert.All(DriveTableLayout.Widths, w => Assert.True(w > 0));
        Assert.Equal(DriveTableLayout.SidePadding, DriveTableLayout.Start(0));
        Assert.Equal(DriveTableLayout.Width - DriveTableLayout.SidePadding - DriveTableLayout.Widths[^1], DriveTableLayout.Start(DriveTableLayout.CapacityColumn));
        Assert.All(Enumerable.Range(1, 11), c => Assert.Equal(DriveTableLayout.Start(c - 1) + DriveTableLayout.Widths[c - 1] + DriveTableLayout.ColumnSpacing, DriveTableLayout.Start(c)));
        Assert.Throws<ArgumentOutOfRangeException>(() => DriveTableLayout.Start(12));
        Assert.Throws<ArgumentOutOfRangeException>(() => DriveTableLayout.Start(-1));
        Assert.Equal(DriveTableLayout.GroupGap, DriveTableLayout.LeadInset.Left);
    }

    [Fact]
    public void The_header_and_every_row_share_one_column_grid_and_use_each_column_once()
    {
        string page = Page;
        string[] grids = [.. Regex.Matches(page, "<views:DriveTableGrid[^>]*>(?<body>.*?)</views:DriveTableGrid>", RegexOptions.Singleline).Select(m => m.Groups["body"].Value)];

        Assert.Equal(2, grids.Length);
        Assert.Contains("x:Name=\"DriveHeader\"", Regex.Match(page, "<views:DriveTableGrid[^>]*>").Value, StringComparison.Ordinal);
        Assert.DoesNotContain("ColumnDefinition", string.Concat(grids), StringComparison.Ordinal);
        foreach (string grid in grids)
        {
            int[] columns = [.. Regex.Matches(Top(grid), "Grid\\.Column=\"(?<c>\\d+)\"").Select(m => int.Parse(m.Groups["c"].Value, System.Globalization.CultureInfo.InvariantCulture))];
            Assert.Equal(Enumerable.Range(1, 11), columns.Where(c => c > 0).Order());
            Assert.Single(Regex.Matches(grid, "Grid\\.Column=\"8\"[^>]*Margin=\"\\{x:Bind services:DriveTableLayout\\.LeadInset\\}\""));
        }

        Assert.Contains("MinWidth=\"{x:Bind services:DriveTableLayout.Width}\"", page, StringComparison.Ordinal);
        string code = Repo.Read("src", "Niskala.UI", "Views", "DriveTableGrid.cs");
        Assert.Contains("foreach (double width in DriveTableLayout.Widths)", code, StringComparison.Ordinal);
        Assert.Contains("ColumnSpacing = DriveTableLayout.ColumnSpacing;", code, StringComparison.Ordinal);
    }

    [Fact]
    public void The_status_cell_shows_a_warning_badge_and_the_map_tab_a_banner_that_opens_health()
    {
        string page = Page;
        Assert.Contains("x:Name=\"HealthBadge\"", page, StringComparison.Ordinal);
        Assert.Contains("Visibility=\"{x:Bind services:Format.Visible(ShowHealthBadge), Mode=OneWay}\"", page, StringComparison.Ordinal);
        Assert.Contains("IsOpen=\"{x:Bind ViewModel.ShowHealthBanner, Mode=OneWay}\"", page, StringComparison.Ordinal);
        Assert.Contains("Command=\"{x:Bind ViewModel.OpenHealthCommand}\"", page, StringComparison.Ordinal);
        Assert.True(page.IndexOf("x:Name=\"HealthBanner\"", StringComparison.Ordinal) < page.IndexOf("FolderBrush=", StringComparison.Ordinal));
        string model = Repo.Read("src", "Niskala.UI", "ViewModels", "DriveOptimizerViewModel.cs");
        Assert.Contains("private void OpenHealth() => Tab = TabSummary;", model, StringComparison.Ordinal);
    }

    [Fact]
    public void The_split_button_has_a_primary_part_and_a_flyout_with_auto_select_and_badged_methods()
    {
        string page = Page;
        int primary = page.IndexOf("x:Name=\"PrimaryButton\"", StringComparison.Ordinal);
        int picker = page.IndexOf("x:Name=\"PickerButton\"", StringComparison.Ordinal);
        Assert.True(primary > 0 && picker > primary);
        Assert.Contains("x:Name=\"PickerFlyout\"", page, StringComparison.Ordinal);
        Assert.Contains("IsOn=\"{x:Bind ViewModel.IsAutoSelect, Mode=TwoWay}\"", page, StringComparison.Ordinal);
        Assert.Contains("ItemsSource=\"{x:Bind ViewModel.Methods}\"", page, StringComparison.Ordinal);
        foreach (string badge in (string[])["IsRecommended", "IsSuitable", "IsNotAdvisable"])
        {
            Assert.Contains($"Visibility=\"{{x:Bind services:Format.Visible({badge})}}\"", page, StringComparison.Ordinal);
        }

        Assert.Contains("x:Name=\"PickerWarningLine\"", page, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"SaveReportButton\"", page, StringComparison.Ordinal);
        Assert.Contains("Background=\"{ThemeResource NiskalaMapFolderBrush}\"", page, StringComparison.Ordinal);
    }

    private static string Top(string grid)
    {
        var depth = 0;
        var top = new System.Text.StringBuilder();
        foreach (Match tag in Regex.Matches(grid, "<(?<close>/)?(?<name>[\\w:.]+)[^>]*?(?<self>/)?>"))
        {
            bool close = tag.Groups["close"].Success, self = tag.Groups["self"].Success;
            if (!close && depth == 0)
            {
                top.Append(tag.Value);
            }

            depth += close ? -1 : self ? 0 : 1;
        }

        return top.ToString();
    }
}

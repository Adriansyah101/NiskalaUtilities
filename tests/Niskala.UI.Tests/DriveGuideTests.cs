using System.Text.RegularExpressions;
using Niskala.Optimizer.Drives;
using Niskala.UI.Services;
using Niskala.UI.ViewModels;

namespace Niskala.UI.Tests;

public sealed partial class DriveGuideTests
{
    private const string AutoBinding = "IsOn=\"{x:Bind ViewModel.IsAutoSelect, Mode=TwoWay}\"";

    private static string Page => Repo.Read("src", "Niskala.UI", "Views", "DriveOptimizerPage.xaml");

    private static DriveVolume Volume(MediaKind media, string fileSystem = "NTFS", bool trim = true) =>
        new('D', "Data", fileSystem, 4096, 1_000_000, 4_096_000_000, 2_048_000_000, media, trim);

    private static DriveSummary Summary(double fragmented, long free, long largest, int gaps = 340) =>
        new(1_000_000, free, 10_000, 100, 400, fragmented, largest, 100, 9_800, 100, 2, 0, 0, FreeFragments: gaps);

    private static StrategyContext Context(ReasonKind kind) => new(kind, 23.4, 8.5, 0.2, 340, 2_048_000_000);

    public static TheoryData<int, bool> Kinds()
    {
        var data = new TheoryData<int, bool>();
        foreach (ReasonKind kind in Enum.GetValues<ReasonKind>())
        {
            data.Add((int)kind, false);
            data.Add((int)kind, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_reason_is_one_short_sentence_in_both_languages(int kind, bool indonesian)
    {
        Strings s = Strings.For(indonesian);

        foreach (DriveMethod method in Enum.GetValues<DriveMethod>())
        {
            string text = s.ReasonText(method, Context((ReasonKind)kind));
            Assert.False(string.IsNullOrWhiteSpace(text));
            Assert.True(text.Length <= 120, text);
            Assert.DoesNotContain('\n', text);
            Assert.EndsWith(".", text, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reasons_quote_the_drive_figures(bool indonesian)
    {
        Strings s = Strings.For(indonesian);

        Assert.Contains("23.4%", s.ReasonText(DriveMethod.Quick, Context(ReasonKind.HeavyFragmentation)), StringComparison.Ordinal);
        Assert.Contains("23.4%", s.ReasonText(DriveMethod.FullZone, Context(ReasonKind.SolidStateWear)), StringComparison.Ordinal);
        Assert.Contains("8.5%", s.ReasonText(DriveMethod.Quick, Context(ReasonKind.LowFreeSpace)), StringComparison.Ordinal);
        string scattered = s.ReasonText(DriveMethod.Consolidate, Context(ReasonKind.ScatteredFreeSpace));
        Assert.Contains("340", scattered, StringComparison.Ordinal);
        Assert.Contains("20%", scattered, StringComparison.Ordinal);
        Assert.Contains("GB", s.ReasonText(DriveMethod.Trim, Context(ReasonKind.SolidStateTrim)), StringComparison.Ordinal);
    }

    [Fact]
    public void An_unanalyzed_ssd_reason_has_no_made_up_figure()
    {
        string text = Strings.For(false).ReasonText(DriveMethod.Quick, new StrategyContext(ReasonKind.SolidStateWear, null, null, null, null, 0));

        Assert.DoesNotContain("%", text, StringComparison.Ordinal);
        Assert.Contains("SSD", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_full_pass_and_a_quick_pass_explain_the_same_drive_differently(bool indonesian)
    {
        Strings s = Strings.For(indonesian);

        foreach (ReasonKind kind in (ReasonKind[])[ReasonKind.HeavyFragmentation, ReasonKind.LightFragmentation, ReasonKind.AlreadyTidy, ReasonKind.LowFreeSpace])
        {
            Assert.NotEqual(s.ReasonText(DriveMethod.Quick, Context(kind)), s.ReasonText(DriveMethod.FullZone, Context(kind)));
        }

        Assert.Equal(s.ReasonText(DriveMethod.FullZone, Context(ReasonKind.HeavyFragmentation)), s.ReasonText(StrategyGoal.MaximumSpeed, Context(ReasonKind.HeavyFragmentation)));
    }

    [Theory]
    [InlineData(MediaKind.Hdd, false)]
    [InlineData(MediaKind.Hdd, true)]
    [InlineData(MediaKind.Ssd, true)]
    [InlineData(MediaKind.Unknown, true)]
    public void Each_method_in_the_picker_gets_its_own_line(MediaKind media, bool analyzed)
    {
        Strings s = Strings.For(false);

        IReadOnlyList<(MethodOption Option, string Reason)> reasons = DriveOptimizerViewModel.MethodReasons(s, Volume(media), analyzed ? Summary(23.4, 400_000, 80_000) : null);

        Assert.Equal(4, reasons.Count);
        Assert.All(reasons, r => Assert.False(string.IsNullOrWhiteSpace(r.Reason)));
        if (media == MediaKind.Hdd)
        {
            Assert.Equal(reasons.Count, reasons.Select(r => r.Reason).Distinct().Count());
        }
    }

    [Fact]
    public void An_analyzed_hard_disk_names_its_fragmentation_and_its_free_space_gaps()
    {
        IReadOnlyList<(MethodOption Option, string Reason)> reasons = DriveOptimizerViewModel.MethodReasons(Strings.For(false), Volume(MediaKind.Hdd), Summary(23.4, 400_000, 80_000));

        Assert.Contains("23.4%", reasons.Single(r => r.Option.Method == DriveMethod.Quick).Reason, StringComparison.Ordinal);
        Assert.Contains("340", reasons.Single(r => r.Option.Method == DriveMethod.Consolidate).Reason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, "Moderate · fine on SSD", "High · no SSD slowdown", "Tidy")]
    [InlineData(true, "Sedang · wajar di SSD", "Tinggi · SSD tetap cepat", "Rapi")]
    public void Ssd_assessments_have_calm_names(bool indonesian, string moderate, string high, string tidy)
    {
        Strings s = Strings.For(indonesian);

        Assert.Equal(moderate, s.AssessmentName(DriveAssessment.SolidStateModerate));
        Assert.Equal(high, s.AssessmentName(DriveAssessment.SolidStateHigh));
        Assert.StartsWith(tidy, s.AssessmentName(DriveAssessment.Tidy), StringComparison.Ordinal);
        Assert.Equal(Enum.GetValues<DriveAssessment>().Length, Enum.GetValues<DriveAssessment>().Select(s.AssessmentName).Distinct().Count());
    }

    [Theory]
    [InlineData(0, true, 1)]
    [InlineData(0, false, 0)]
    [InlineData(3, true, 3)]
    [InlineData(2, false, 2)]
    public void The_drawer_counts_queued_drives_or_the_one_selected(int queued, bool selected, int expected) =>
        Assert.Equal(expected, DriveOptimizerViewModel.GuideCount(queued, selected));

    [Theory]
    [InlineData(false, "1 drive selected", "3 drives selected")]
    [InlineData(true, "1 drive dipilih", "3 drive dipilih")]
    public void The_drawer_subtitle_reads_naturally(bool indonesian, string one, string three)
    {
        Strings s = Strings.For(indonesian);

        Assert.Equal(one, s.GuideDrivesSelected(1));
        Assert.Equal(three, s.GuideDrivesSelected(3));
    }

    [Theory]
    [InlineData(false, "Max Speed", "Low Impact", "Consolidate")]
    [InlineData(true, "Kecepatan Maks", "Dampak Ringan", "Satukan Ruang")]
    public void Goal_buttons_use_short_names_that_fit_one_line(bool indonesian, string speed, string impact, string reclaim)
    {
        Strings s = Strings.For(indonesian);

        Assert.Equal([speed, impact, reclaim], [s.GoalShortName(StrategyGoal.MaximumSpeed), s.GoalShortName(StrategyGoal.LowImpact), s.GoalShortName(StrategyGoal.ReclaimSpace)]);
        Assert.All(StrategyGuide.AllGoals, g => Assert.True(s.GoalShortName(g).Length <= 15, s.GoalShortName(g)));
    }

    [Fact]
    public void The_map_header_shows_free_space_fragments_once_they_are_known()
    {
        Strings s = Strings.For(false);
        var map = new DriveMap(1_000);

        Assert.Empty(DriveOptimizerViewModel.MapFragmentsText(s, null));
        Assert.Empty(DriveOptimizerViewModel.MapFragmentsText(s, map));
        map.FreeFragments = 1;
        Assert.Equal("1 free-space fragment", DriveOptimizerViewModel.MapFragmentsText(s, map));
        map.FreeFragments = 1_204;
        Assert.Equal($"{1_204.ToString("N0", Strings.Current.Culture)} free-space fragments", DriveOptimizerViewModel.MapFragmentsText(s, map));
        Assert.Equal($"{1_204.ToString("N0", Strings.Current.Culture)} fragmen ruang kosong", DriveOptimizerViewModel.MapFragmentsText(Strings.For(true), map));
    }

    [Theory]
    [InlineData(false, "Paging / swap")]
    [InlineData(true, "Paging / swap")]
    public void Paging_has_its_own_legend_name(bool indonesian, string expected)
    {
        Strings s = Strings.For(indonesian);

        Assert.Equal(expected, s.LegendName(ClusterState.Paging));
        Assert.NotEqual(s.LegendName(ClusterState.System), s.LegendName(ClusterState.Paging));
        Assert.Equal(Enum.GetValues<ClusterState>().Length, Enum.GetValues<ClusterState>().Select(s.LegendName).Distinct().Count());
        Assert.NotEmpty(s.InspectorPaging(4096));
    }

    [Fact]
    public void The_goal_bar_is_three_equal_columns_of_one_height()
    {
        string page = Page;
        int start = page.IndexOf("x:Name=\"GoalBar\"", StringComparison.Ordinal);
        string bar = page[start..page.IndexOf("</Grid>", start, StringComparison.Ordinal)];

        Assert.Contains("Height=\"36\"", bar, StringComparison.Ordinal);
        Assert.Equal(3, Regex.Matches(bar, "<ColumnDefinition Width=\"1\\*\" />").Count);
        Assert.Equal(3, Regex.Matches(bar, "<ToggleButton ").Count);
        Assert.Equal(3, Regex.Matches(bar, "VerticalAlignment=\"Stretch\"").Count);
        Assert.Equal(3, Regex.Matches(bar, "TextWrapping=\"NoWrap\"").Count);
        foreach (string name in (string[])["SpeedGoalShort", "ImpactGoalShort", "ReclaimGoalShort"])
        {
            Assert.Contains($"ViewModel.{name}", bar, StringComparison.Ordinal);
        }

        Assert.Contains("ViewModel.GuideSubtitle, Mode=OneWay", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Alternatives_fold_away_and_the_footer_stays_pinned()
    {
        string page = Page;
        int drawer = page.IndexOf("x:Name=\"GuideDrawer\"", StringComparison.Ordinal);
        int scroller = page.IndexOf("x:Name=\"GuideScroller\"", StringComparison.Ordinal);
        int expander = page.IndexOf("x:Name=\"AlternativesExpander\"", StringComparison.Ordinal);
        int strategies = page.IndexOf("ItemsSource=\"{x:Bind ViewModel.Strategies}\"", StringComparison.Ordinal);
        int footer = page.IndexOf("x:Name=\"GuideFooter\"", StringComparison.Ordinal);
        int expanderEnd = page.IndexOf("</views:Accordion>", expander, StringComparison.Ordinal);
        int toggle = page.IndexOf("x:Name=\"AlternativesToggle\"", StringComparison.Ordinal);

        Assert.True(drawer > 0 && drawer < scroller && scroller < toggle && toggle < expander && expander < strategies && strategies < expanderEnd && expanderEnd < footer);
        Assert.Contains("<views:Accordion x:Name=\"AlternativesExpander\" IsExpanded=\"False\">", page, StringComparison.Ordinal);
        Assert.Contains("<views:FoldChevron x:Name=\"AlternativesChevron\"", page[toggle..expander], StringComparison.Ordinal);
        Assert.Contains("Click=\"OnAlternativesClick\"", page[toggle..expander], StringComparison.Ordinal);
        Assert.DoesNotContain("<Expander", page, StringComparison.Ordinal);
        string code = Repo.Read("src", "Niskala.UI", "Views", "DriveOptimizerPage.xaml.cs");
        Assert.Contains("AlternativesExpander.IsExpanded = open;", code, StringComparison.Ordinal);
        Assert.Contains("AlternativesChevron.IsExpanded = open;", code, StringComparison.Ordinal);
        Assert.Contains("Grid.Row=\"1\"", page[scroller..(scroller + 120)], StringComparison.Ordinal);
        Assert.Contains("Grid.Row=\"2\"", page[footer..(footer + 80)], StringComparison.Ordinal);

        string footerXaml = page[footer..page.IndexOf("</Border>", footer, StringComparison.Ordinal)];
        int apply = footerXaml.IndexOf("x:Name=\"ApplyGuideButton\"", StringComparison.Ordinal);
        int analyze = footerXaml.IndexOf("x:Name=\"AnalyzeOnlyButton\"", StringComparison.Ordinal);
        int auto = footerXaml.IndexOf("x:Name=\"GuideAutoSwitch\"", StringComparison.Ordinal);
        Assert.True(apply >= 0 && apply < analyze && analyze < auto);
        Assert.Contains("AccentButtonStyle", footerXaml[apply..analyze], StringComparison.Ordinal);
        Assert.Contains("ViewModel.AnalyzeCommand", footerXaml[analyze..auto], StringComparison.Ordinal);
        Assert.Contains("ViewModel.S.GuideAutoToggle", footerXaml[auto..], StringComparison.Ordinal);
    }

    [Fact]
    public void The_drawer_toggle_and_the_split_button_switch_share_one_two_way_setting()
    {
        string page = Page;

        Assert.Equal(2, Regex.Matches(page, Regex.Escape(AutoBinding)).Count);
        int flyout = page.IndexOf("x:Name=\"AutoSwitch\"", StringComparison.Ordinal);
        int drawer = page.IndexOf("x:Name=\"GuideAutoSwitch\"", StringComparison.Ordinal);
        Assert.Contains(AutoBinding, page[flyout..(flyout + 120)], StringComparison.Ordinal);
        Assert.Contains(AutoBinding, page[drawer..(drawer + 120)], StringComparison.Ordinal);
        Assert.Contains("partial void OnIsAutoSelectChanged", Repo.Read("src", "Niskala.UI", "ViewModels", "DriveOptimizerViewModel.cs"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, "Choose the best strategy automatically", "Analyze only", "Alternatives")]
    [InlineData(true, "Pilih strategi terbaik secara otomatis", "Hanya analisis", "Alternatif")]
    public void The_drawer_labels_are_localized(bool indonesian, string auto, string analyze, string alternatives)
    {
        Strings s = Strings.For(indonesian);

        Assert.Equal(auto, s.GuideAutoToggle);
        Assert.Equal(analyze, s.GuideAnalyzeOnly);
        Assert.Equal(alternatives, s.GuideAlternatives);
    }

    [Fact]
    public void The_map_header_sits_above_the_map_and_paging_has_a_brush_and_legend()
    {
        string page = Page;
        int header = page.IndexOf("x:Name=\"MapHeader\"", StringComparison.Ordinal);
        int fragments = page.IndexOf("x:Name=\"MapFragmentsText\"", StringComparison.Ordinal);
        int map = page.IndexOf("<views:DriveMapView x:Name=\"Map\"", StringComparison.Ordinal);

        Assert.True(header > 0 && header < fragments && fragments < map);
        Assert.Contains("ViewModel.MapFreeFragmentsText, Mode=OneWay", page, StringComparison.Ordinal);
        Assert.Contains("ViewModel.MapDriveText", page[header..map], StringComparison.Ordinal);
        Assert.Contains("PagingBrush=\"{ThemeResource NiskalaMapPagingBrush}\"", page, StringComparison.Ordinal);
        Assert.Contains("ViewModel.S.LegendPaging", page, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(Repo.Read("src", "Niskala.UI", "App.xaml"), "x:Key=\"NiskalaMapPagingBrush\"").Count);
    }

    [Fact]
    public void The_assessment_cell_has_one_text_per_tone_and_ssd_stays_neutral()
    {
        string page = Page;
        int cell = page.IndexOf("x:Name=\"AssessmentCell\"", StringComparison.Ordinal);
        string xaml = page[cell..page.IndexOf("</Grid>", cell, StringComparison.Ordinal)];

        foreach (string tone in (string[])["IsNeutralTone", "IsGoodTone", "IsCautionTone", "IsWarningTone"])
        {
            Assert.Contains($"Format.Visible({tone})", xaml, StringComparison.Ordinal);
        }

        Assert.Contains("NiskalaDangerBrush", xaml, StringComparison.Ordinal);
        Assert.All(new[] { DriveAssessment.SolidStateModerate, DriveAssessment.SolidStateHigh }, a => Assert.Equal(AssessmentTone.Neutral, DriveAssessor.Tone(a)));
    }
}

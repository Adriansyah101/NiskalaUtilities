using Niskala.Optimizer.Drives;

namespace Niskala.Optimizer.Tests;

public sealed class StrategyReasonTests
{
    private const long Clusters = 1_000_000;

    private static DriveVolume Volume(MediaKind media, string fileSystem = "NTFS", bool trim = true) =>
        new('D', "Data", fileSystem, 4096, Clusters, Clusters * 4096, Clusters * 2048, media, trim);

    private static DriveSummary Summary(double fragmentedPercent, long freeClusters, long largestFree, int gaps = 120) =>
        new(Clusters, freeClusters, 10_000, 100, 400, fragmentedPercent, largestFree, 100, 9_800, 100, 2, 0, 0, FreeFragments: gaps);

    [Theory]
    [InlineData(DriveMethod.Quick, ReasonKind.SolidStateWear)]
    [InlineData(DriveMethod.Consolidate, ReasonKind.SolidStateWear)]
    [InlineData(DriveMethod.FullZone, ReasonKind.SolidStateWear)]
    [InlineData(DriveMethod.Trim, ReasonKind.SolidStateTrim)]
    public void An_ssd_explains_wear_for_moves_and_free_bytes_for_trim(DriveMethod method, ReasonKind expected)
    {
        StrategyContext context = StrategyGuide.Explain(method, Volume(MediaKind.Ssd), Summary(40, 500_000, 400_000));

        Assert.Equal(expected, context.Kind);
        Assert.Equal(40, context.FragmentedPercent);
        Assert.Equal(Clusters * 2048, context.FreeBytes);
        Assert.True(context.IsAnalyzed);
    }

    [Fact]
    public void An_ssd_without_trim_says_so()
    {
        Assert.Equal(ReasonKind.TrimUnsupported, StrategyGuide.Explain(DriveMethod.Trim, Volume(MediaKind.Ssd, trim: false), null).Kind);
        Assert.False(StrategyGuide.Explain(DriveMethod.Quick, Volume(MediaKind.Ssd), null).IsAnalyzed);
    }

    [Fact]
    public void A_hard_disk_before_analysis_asks_for_one_and_trim_is_not_for_it()
    {
        DriveVolume hdd = Volume(MediaKind.Hdd);

        Assert.All(new[] { DriveMethod.Quick, DriveMethod.Consolidate, DriveMethod.FullZone }, m =>
        {
            StrategyContext context = StrategyGuide.Explain(m, hdd, null);
            Assert.Equal(ReasonKind.NeedsAnalysis, context.Kind);
            Assert.Null(context.FragmentedPercent);
            Assert.Null(context.FreePercent);
        });
        Assert.Equal(ReasonKind.HardDiskNoTrim, StrategyGuide.Explain(DriveMethod.Trim, hdd, Summary(30, 500_000, 400_000)).Kind);
    }

    [Theory]
    [InlineData(30, 500_000, ReasonKind.HeavyFragmentation)]
    [InlineData(5, 500_000, ReasonKind.LightFragmentation)]
    [InlineData(1, 500_000, ReasonKind.AlreadyTidy)]
    [InlineData(30, 100_000, ReasonKind.LowFreeSpace)]
    public void Quick_and_full_passes_follow_fragmentation_and_free_space(double fragmented, long free, ReasonKind expected)
    {
        DriveSummary summary = Summary(fragmented, free, free);

        Assert.Equal(expected, StrategyGuide.Explain(DriveMethod.Quick, Volume(MediaKind.Hdd), summary).Kind);
        Assert.Equal(expected, StrategyGuide.Explain(DriveMethod.FullZone, Volume(MediaKind.Hdd), summary).Kind);
        Assert.Equal(expected, StrategyGuide.Explain(StrategyGoal.LowImpact, Volume(MediaKind.Hdd), summary).Kind);
    }

    [Fact]
    public void Consolidation_reports_how_scattered_the_free_space_is()
    {
        StrategyContext scattered = StrategyGuide.Explain(DriveMethod.Consolidate, Volume(MediaKind.Hdd), Summary(5, 500_000, 100_000, gaps: 340));
        StrategyContext joined = StrategyGuide.Explain(StrategyGoal.ReclaimSpace, Volume(MediaKind.Hdd), Summary(5, 500_000, 450_000));

        Assert.Equal(ReasonKind.ScatteredFreeSpace, scattered.Kind);
        Assert.Equal(340, scattered.FreeFragments);
        Assert.Equal(0.2, scattered.LargestFreeShare!.Value, 3);
        Assert.Equal(50, scattered.FreePercent!.Value, 3);
        Assert.Equal(ReasonKind.JoinedFreeSpace, joined.Kind);
        Assert.Equal(0.9, joined.LargestFreeShare!.Value, 3);
    }

    [Fact]
    public void Unknown_media_and_fixed_file_systems_name_their_own_reason()
    {
        DriveSummary summary = Summary(30, 500_000, 400_000);

        Assert.Equal(ReasonKind.UnknownMedia, StrategyGuide.Explain(DriveMethod.Quick, Volume(MediaKind.Unknown), summary).Kind);
        Assert.Equal(ReasonKind.UnsupportedFileSystem, StrategyGuide.Explain(DriveMethod.Quick, Volume(MediaKind.Hdd, "ReFS"), summary).Kind);
    }

    [Fact]
    public void Each_method_on_one_drive_gets_its_own_reason()
    {
        DriveSummary summary = Summary(30, 500_000, 100_000);
        DriveVolume hdd = Volume(MediaKind.Hdd);

        ReasonKind[] kinds = [.. new[] { DriveMethod.Quick, DriveMethod.Consolidate, DriveMethod.Trim }.Select(m => StrategyGuide.Explain(m, hdd, summary).Kind)];

        Assert.Equal([ReasonKind.HeavyFragmentation, ReasonKind.ScatteredFreeSpace, ReasonKind.HardDiskNoTrim], kinds);
    }

    [Theory]
    [InlineData(MediaKind.Hdd, 1, DriveAssessment.Tidy, AssessmentTone.Good)]
    [InlineData(MediaKind.Hdd, 2, DriveAssessment.SlightlyFragmented, AssessmentTone.Caution)]
    [InlineData(MediaKind.Hdd, 10, DriveAssessment.HeavilyFragmented, AssessmentTone.Warning)]
    [InlineData(MediaKind.Ssd, 2, DriveAssessment.Tidy, AssessmentTone.Good)]
    [InlineData(MediaKind.Ssd, 9.9, DriveAssessment.Tidy, AssessmentTone.Good)]
    [InlineData(MediaKind.Ssd, 10, DriveAssessment.SolidStateModerate, AssessmentTone.Neutral)]
    [InlineData(MediaKind.Ssd, 49, DriveAssessment.SolidStateModerate, AssessmentTone.Neutral)]
    [InlineData(MediaKind.Ssd, 50, DriveAssessment.SolidStateHigh, AssessmentTone.Neutral)]
    [InlineData(MediaKind.Ssd, 95, DriveAssessment.SolidStateHigh, AssessmentTone.Neutral)]
    public void Ssd_assessments_use_looser_thresholds_and_never_warn(MediaKind media, double fragmented, DriveAssessment expected, AssessmentTone tone)
    {
        DriveAssessment assessment = DriveAssessor.Assess(Summary(fragmented, 500_000, 400_000), media);

        Assert.Equal(expected, assessment);
        Assert.Equal(tone, DriveAssessor.Tone(assessment));
    }

    [Fact]
    public void The_report_assesses_an_ssd_with_the_ssd_scale()
    {
        FakeDisk disk = new FakeDisk(1_000, MediaKind.Ssd).File("a.dat", (0, 5), (100, 5)).File("b.dat", (200, 5), (300, 5)).File("c.dat", (400, 10));
        DriveAnalysis analysis = new DriveAnalyzer(disk).Analyze(disk.Volume, null, CancellationToken.None);

        DriveReport report = DriveReports.Build(disk.Volume, analysis, null, "0.3.6", DateTimeOffset.UnixEpoch);

        Assert.True(analysis.Summary().FragmentedPercent >= DriveAssessor.SolidStateHighPercent);
        Assert.Equal(DriveAssessment.SolidStateHigh, report.Summary!.Assessment);
        Assert.Equal(DriveAssessment.HeavilyFragmented, DriveAssessor.Assess(analysis.Summary()));
    }
}

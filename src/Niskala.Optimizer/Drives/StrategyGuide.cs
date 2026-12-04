namespace Niskala.Optimizer.Drives;

public enum StrategyGoal
{
    MaximumSpeed,
    LowImpact,
    ReclaimSpace,
}

public enum StrategyVerdict
{
    NeedsAnalysis,
    Recommended,
    AlreadyTidy,
    TrimOnly,
    AnalyzeOnly,
}

public enum StrategyReason
{
    NotAnalyzed,
    HeavyFragmentation,
    LightFragmentation,
    ScatteredFreeSpace,
    LowFreeSpace,
    AlreadyTidy,
    SolidState,
    UnknownMedia,
    UnsupportedFileSystem,
}

public enum StrategyFit
{
    Recommended,
    Suitable,
    Limited,
    NotApplicable,
}

public enum ReasonKind
{
    NeedsAnalysis,
    HeavyFragmentation,
    LightFragmentation,
    AlreadyTidy,
    ScatteredFreeSpace,
    JoinedFreeSpace,
    LowFreeSpace,
    SolidStateWear,
    SolidStateTrim,
    TrimUnsupported,
    HardDiskNoTrim,
    UnknownMedia,
    UnsupportedFileSystem,
}

public sealed record StrategyContext(ReasonKind Kind, double? FragmentedPercent, double? FreePercent, double? LargestFreeShare, int? FreeFragments, long FreeBytes)
{
    public bool IsAnalyzed => FragmentedPercent is not null;
}

public sealed record StrategyOption(StrategyGoal Goal, DefragMode Mode, StrategyFit Fit)
{
    public bool CanApply => Fit is StrategyFit.Recommended or StrategyFit.Suitable or StrategyFit.Limited;
}

public sealed record StrategyAdvice(StrategyVerdict Verdict, StrategyReason Reason, StrategyGoal? Recommended, IReadOnlyList<StrategyOption> Options, DriveAction Action)
{
    public bool UsesTrim => Action == DriveAction.Trim;

    public bool AllowsRelocation => Options.Any(o => o.CanApply);

    public StrategyOption Option(StrategyGoal goal) => Options.First(o => o.Goal == goal);
}

public static class StrategyGuide
{
    public const double HeavyFragmentedPercent = 10;
    public const double TidyFragmentedPercent = 2;
    public const double LowFreePercent = 15;
    public const double ScatteredFreeShare = 0.5;
    public const double TidyFreeShare = 0.8;

    private static readonly StrategyGoal[] Goals = [StrategyGoal.MaximumSpeed, StrategyGoal.LowImpact, StrategyGoal.ReclaimSpace];

    public static IReadOnlyList<StrategyGoal> AllGoals => Goals;

    public static DefragMode ModeFor(StrategyGoal goal) => goal switch
    {
        StrategyGoal.MaximumSpeed => DefragMode.FullZone,
        StrategyGoal.ReclaimSpace => DefragMode.Consolidate,
        _ => DefragMode.Quick,
    };

    public static StrategyGoal GoalFor(DefragMode mode) => mode switch
    {
        DefragMode.FullZone => StrategyGoal.MaximumSpeed,
        DefragMode.Consolidate => StrategyGoal.ReclaimSpace,
        _ => StrategyGoal.LowImpact,
    };

    public static double FreePercent(DriveSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        return summary.TotalClusters <= 0 ? 0 : summary.FreeClusters * 100.0 / summary.TotalClusters;
    }

    public static double FreeShare(DriveSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        return summary.FreeClusters <= 0 ? 1 : Math.Clamp(summary.LargestFreeClusters / (double)summary.FreeClusters, 0, 1);
    }

    public static StrategyAdvice Advise(DriveVolume volume, DriveSummary? summary)
    {
        ArgumentNullException.ThrowIfNull(volume);
        if (volume.Media == MediaKind.Ssd)
        {
            return Closed(StrategyVerdict.TrimOnly, StrategyReason.SolidState, DriveAction.Trim);
        }

        if (volume.Media != MediaKind.Hdd)
        {
            return Closed(StrategyVerdict.AnalyzeOnly, StrategyReason.UnknownMedia, DriveAction.AnalyzeOnly);
        }

        if (!volume.SupportsMoves)
        {
            return Closed(StrategyVerdict.AnalyzeOnly, StrategyReason.UnsupportedFileSystem, DriveAction.AnalyzeOnly);
        }

        if (summary is null)
        {
            return new StrategyAdvice(StrategyVerdict.NeedsAnalysis, StrategyReason.NotAnalyzed, null, Fits(null, limitSpeed: false), DriveAction.Defragment);
        }

        double fragmented = summary.FragmentedPercent;
        double share = FreeShare(summary);
        bool low = FreePercent(summary) < LowFreePercent;
        if (fragmented < TidyFragmentedPercent && share >= TidyFreeShare)
        {
            return new StrategyAdvice(StrategyVerdict.AlreadyTidy, StrategyReason.AlreadyTidy, null, Fits(null, low), DriveAction.Defragment);
        }

        (StrategyGoal goal, StrategyReason reason) = low ? (StrategyGoal.LowImpact, StrategyReason.LowFreeSpace)
            : fragmented >= HeavyFragmentedPercent ? (StrategyGoal.MaximumSpeed, StrategyReason.HeavyFragmentation)
            : share < ScatteredFreeShare ? (StrategyGoal.ReclaimSpace, StrategyReason.ScatteredFreeSpace)
            : (StrategyGoal.LowImpact, StrategyReason.LightFragmentation);
        return new StrategyAdvice(StrategyVerdict.Recommended, reason, goal, Fits(goal, low), DriveAction.Defragment);
    }

    public static StrategyContext Explain(StrategyGoal goal, DriveVolume volume, DriveSummary? summary) =>
        Explain(StrategyPicker.MethodOf(ModeFor(goal)), volume, summary);

    public static StrategyContext Explain(DriveMethod method, DriveVolume volume, DriveSummary? summary)
    {
        ArgumentNullException.ThrowIfNull(volume);
        double? fragmented = summary?.FragmentedPercent;
        double? free = summary is null ? null : FreePercent(summary);
        double? share = summary is null ? null : FreeShare(summary);
        int? gaps = summary?.FreeFragments;
        StrategyContext With(ReasonKind kind) => new(kind, fragmented, free, share, gaps, volume.FreeBytes);
        bool relocates = StrategyPicker.Relocates(method);
        if (volume.Media == MediaKind.Ssd)
        {
            return With(relocates ? ReasonKind.SolidStateWear : volume.TrimSupported ? ReasonKind.SolidStateTrim : ReasonKind.TrimUnsupported);
        }

        if (volume.Media != MediaKind.Hdd)
        {
            return With(ReasonKind.UnknownMedia);
        }

        if (!relocates)
        {
            return With(ReasonKind.HardDiskNoTrim);
        }

        if (!volume.SupportsMoves)
        {
            return With(ReasonKind.UnsupportedFileSystem);
        }

        if (summary is null)
        {
            return With(ReasonKind.NeedsAnalysis);
        }

        if (method == DriveMethod.Consolidate)
        {
            return With(FreeShare(summary) < ScatteredFreeShare ? ReasonKind.ScatteredFreeSpace : ReasonKind.JoinedFreeSpace);
        }

        return With(FreePercent(summary) < LowFreePercent ? ReasonKind.LowFreeSpace
            : summary.FragmentedPercent >= HeavyFragmentedPercent ? ReasonKind.HeavyFragmentation
            : summary.FragmentedPercent < TidyFragmentedPercent ? ReasonKind.AlreadyTidy
            : ReasonKind.LightFragmentation);
    }

    private static StrategyAdvice Closed(StrategyVerdict verdict, StrategyReason reason, DriveAction action) =>
        new(verdict, reason, null, [.. Goals.Select(g => new StrategyOption(g, ModeFor(g), StrategyFit.NotApplicable))], action);

    private static StrategyOption[] Fits(StrategyGoal? recommended, bool limitSpeed) =>
    [
        .. Goals.Select(g => new StrategyOption(
            g,
            ModeFor(g),
            g == recommended ? StrategyFit.Recommended
            : limitSpeed && g == StrategyGoal.MaximumSpeed ? StrategyFit.Limited
            : StrategyFit.Suitable)),
    ];
}

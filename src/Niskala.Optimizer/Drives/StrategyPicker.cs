namespace Niskala.Optimizer.Drives;

public enum DriveMethod
{
    Quick,
    Consolidate,
    FullZone,
    Trim,
}

public enum MethodBadge
{
    Recommended,
    Suitable,
    NotAdvisable,
}

public enum MethodNote
{
    None,
    SolidStateWear,
    NoTrimOnHardDisk,
    TrimUnsupported,
    LimitedRoom,
    UnknownMedia,
    UnsupportedFileSystem,
}

public sealed record MethodOption(DriveMethod Method, MethodBadge Badge, MethodNote Note, bool CanRun)
{
    public bool Relocates => StrategyPicker.Relocates(Method);
}

public readonly record struct MethodSelection(bool Auto, DriveMethod Method)
{
    public static MethodSelection Automatic { get; } = new(true, DriveMethod.Quick);

    public DriveMethod For(DriveVolume volume, DriveSummary? summary) => Auto ? StrategyPicker.AutoMethod(volume, summary) : Method;
}

public static class StrategyPicker
{
    private static readonly DriveMethod[] Order = [DriveMethod.Quick, DriveMethod.Consolidate, DriveMethod.FullZone, DriveMethod.Trim];

    public static IReadOnlyList<DriveMethod> Methods => Order;

    public static bool Relocates(DriveMethod method) => method != DriveMethod.Trim;

    public static DefragMode ModeOf(DriveMethod method) => method switch
    {
        DriveMethod.Consolidate => DefragMode.Consolidate,
        DriveMethod.FullZone => DefragMode.FullZone,
        _ => DefragMode.Quick,
    };

    public static DriveMethod MethodOf(DefragMode mode) => mode switch
    {
        DefragMode.Consolidate => DriveMethod.Consolidate,
        DefragMode.FullZone => DriveMethod.FullZone,
        _ => DriveMethod.Quick,
    };

    public static bool CanRun(DriveMethod method, DriveVolume volume)
    {
        ArgumentNullException.ThrowIfNull(volume);
        return method == DriveMethod.Trim
            ? volume.Media == MediaKind.Ssd && volume.TrimSupported
            : volume.Media == MediaKind.Hdd && volume.CanRelocate;
    }

    public static DriveMethod AutoMethod(DriveVolume volume, DriveSummary? summary)
    {
        ArgumentNullException.ThrowIfNull(volume);
        if (volume.Media == MediaKind.Ssd)
        {
            return DriveMethod.Trim;
        }

        StrategyAdvice advice = StrategyGuide.Advise(volume, summary);
        return MethodOf(StrategyGuide.ModeFor(advice.Recommended ?? StrategyGoal.LowImpact));
    }

    public static MethodOption Evaluate(DriveMethod method, DriveVolume volume, DriveSummary? summary) =>
        Evaluate(volume, summary).First(o => o.Method == method);

    public static IReadOnlyList<MethodOption> Evaluate(DriveVolume volume, DriveSummary? summary)
    {
        ArgumentNullException.ThrowIfNull(volume);
        return volume.Media switch
        {
            MediaKind.Ssd => [.. Order.Select(m => SolidState(m, volume))],
            MediaKind.Hdd when volume.SupportsMoves => HardDisk(volume, summary),
            MediaKind.Hdd => [.. Order.Select(m => new MethodOption(m, MethodBadge.NotAdvisable, Relocates(m) ? MethodNote.UnsupportedFileSystem : MethodNote.NoTrimOnHardDisk, false))],
            _ => [.. Order.Select(m => new MethodOption(m, MethodBadge.NotAdvisable, MethodNote.UnknownMedia, false))],
        };
    }

    private static MethodOption SolidState(DriveMethod method, DriveVolume volume)
    {
        if (Relocates(method))
        {
            return new MethodOption(method, MethodBadge.NotAdvisable, MethodNote.SolidStateWear, false);
        }

        return volume.TrimSupported
            ? new MethodOption(method, MethodBadge.Recommended, MethodNote.None, true)
            : new MethodOption(method, MethodBadge.NotAdvisable, MethodNote.TrimUnsupported, false);
    }

    private static MethodOption[] HardDisk(DriveVolume volume, DriveSummary? summary)
    {
        StrategyAdvice advice = StrategyGuide.Advise(volume, summary);
        StrategyGoal recommended = advice.Recommended ?? StrategyGoal.LowImpact;
        return
        [
            .. Order.Select(method =>
            {
                if (!Relocates(method))
                {
                    return new MethodOption(method, MethodBadge.NotAdvisable, MethodNote.NoTrimOnHardDisk, false);
                }

                StrategyGoal goal = StrategyGuide.GoalFor(ModeOf(method));
                StrategyFit fit = advice.Option(goal).Fit;
                bool runs = CanRun(method, volume);
                return goal == recommended && fit != StrategyFit.Limited
                    ? new MethodOption(method, MethodBadge.Recommended, MethodNote.None, runs)
                    : fit == StrategyFit.Limited
                    ? new MethodOption(method, MethodBadge.NotAdvisable, MethodNote.LimitedRoom, runs)
                    : new MethodOption(method, MethodBadge.Suitable, MethodNote.None, runs);
            }),
        ];
    }
}

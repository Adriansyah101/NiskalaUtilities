using Niskala.Optimizer.Drives;

namespace Niskala.Optimizer.Tests;

public sealed class StrategyPickerTests
{
    private const long Clusters = 1_000_000;

    private static readonly DriveMethod[] Relocations = [DriveMethod.Quick, DriveMethod.Consolidate, DriveMethod.FullZone];

    private static DriveVolume Volume(MediaKind media, string fileSystem = "NTFS", bool trim = true) =>
        new('D', "Data", fileSystem, 4096, Clusters, Clusters * 4096, Clusters * 2048, media, trim);

    private static DriveSummary Summary(double fragmentedPercent, long freeClusters, long largestFree) =>
        new(Clusters, freeClusters, 10_000, 100, 400, fragmentedPercent, largestFree, 100, 9_800, 100, 2, 0, 0);

    private static MethodOption Option(IReadOnlyList<MethodOption> options, DriveMethod method) => options.Single(o => o.Method == method);

    [Fact]
    public void The_picker_lists_four_methods_in_a_fixed_order_and_maps_them_to_defrag_modes()
    {
        Assert.Equal([DriveMethod.Quick, DriveMethod.Consolidate, DriveMethod.FullZone, DriveMethod.Trim], StrategyPicker.Methods);
        Assert.All(Relocations, m => Assert.True(StrategyPicker.Relocates(m)));
        Assert.False(StrategyPicker.Relocates(DriveMethod.Trim));
        Assert.All(Enum.GetValues<DefragMode>(), mode => Assert.Equal(mode, StrategyPicker.ModeOf(StrategyPicker.MethodOf(mode))));
        Assert.Equal(DefragMode.Quick, StrategyPicker.ModeOf(DriveMethod.Trim));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void On_a_solid_state_drive_trim_is_recommended_and_every_relocation_is_not_advisable_and_locked(bool analyzed)
    {
        DriveVolume ssd = Volume(MediaKind.Ssd);
        IReadOnlyList<MethodOption> options = StrategyPicker.Evaluate(ssd, analyzed ? Summary(40, 100_000, 1_000) : null);

        Assert.Equal(StrategyPicker.Methods, options.Select(o => o.Method));
        Assert.Equal(new MethodOption(DriveMethod.Trim, MethodBadge.Recommended, MethodNote.None, true), Option(options, DriveMethod.Trim));
        Assert.All(Relocations, m => Assert.Equal(new MethodOption(m, MethodBadge.NotAdvisable, MethodNote.SolidStateWear, false), Option(options, m)));
        Assert.All(Relocations, m => Assert.False(StrategyPicker.CanRun(m, ssd)));
        Assert.Equal(DriveMethod.Trim, StrategyPicker.AutoMethod(ssd, null));
    }

    [Fact]
    public void A_solid_state_drive_without_trim_has_no_runnable_method()
    {
        IReadOnlyList<MethodOption> options = StrategyPicker.Evaluate(Volume(MediaKind.Ssd, trim: false), null);

        Assert.Equal(new MethodOption(DriveMethod.Trim, MethodBadge.NotAdvisable, MethodNote.TrimUnsupported, false), Option(options, DriveMethod.Trim));
        Assert.DoesNotContain(options, o => o.CanRun);
    }

    [Theory]
    [InlineData(25, 500_000, 450_000, DriveMethod.FullZone)]
    [InlineData(5, 500_000, 450_000, DriveMethod.Quick)]
    [InlineData(5, 500_000, 100_000, DriveMethod.Consolidate)]
    public void On_a_hard_disk_the_guide_goal_is_recommended_and_the_other_relocations_are_suitable(double fragmented, long free, long largest, DriveMethod expected)
    {
        DriveVolume hdd = Volume(MediaKind.Hdd);
        DriveSummary summary = Summary(fragmented, free, largest);
        IReadOnlyList<MethodOption> options = StrategyPicker.Evaluate(hdd, summary);

        Assert.Equal(MethodBadge.Recommended, Option(options, expected).Badge);
        Assert.Single(options, o => o.Badge == MethodBadge.Recommended);
        Assert.All(Relocations.Where(m => m != expected), m => Assert.Equal(MethodBadge.Suitable, Option(options, m).Badge));
        Assert.All(Relocations, m => Assert.True(Option(options, m).CanRun));
        Assert.Equal(new MethodOption(DriveMethod.Trim, MethodBadge.NotAdvisable, MethodNote.NoTrimOnHardDisk, false), Option(options, DriveMethod.Trim));
        Assert.Equal(expected, StrategyPicker.AutoMethod(hdd, summary));
        Assert.Equal(expected, MethodSelection.Automatic.For(hdd, summary));
    }

    [Fact]
    public void An_unanalyzed_hard_disk_recommends_the_light_quick_defrag()
    {
        IReadOnlyList<MethodOption> options = StrategyPicker.Evaluate(Volume(MediaKind.Hdd), null);

        Assert.Equal(MethodBadge.Recommended, Option(options, DriveMethod.Quick).Badge);
        Assert.Equal(DriveMethod.Quick, StrategyPicker.AutoMethod(Volume(MediaKind.Hdd), null));
    }

    [Fact]
    public void Little_free_space_makes_full_zone_not_advisable_but_still_runnable()
    {
        MethodOption full = StrategyPicker.Evaluate(DriveMethod.FullZone, Volume(MediaKind.Hdd), Summary(25, 50_000, 40_000));

        Assert.Equal(new MethodOption(DriveMethod.FullZone, MethodBadge.NotAdvisable, MethodNote.LimitedRoom, true), full);
    }

    [Theory]
    [InlineData(MediaKind.Unknown, "NTFS", MethodNote.UnknownMedia)]
    [InlineData(MediaKind.Hdd, "ReFS", MethodNote.UnsupportedFileSystem)]
    public void Unknown_media_and_unmovable_file_systems_lock_every_relocation(MediaKind media, string fileSystem, MethodNote note)
    {
        IReadOnlyList<MethodOption> options = StrategyPicker.Evaluate(Volume(media, fileSystem), Summary(30, 500_000, 400_000));

        Assert.All(options, o => Assert.Equal(MethodBadge.NotAdvisable, o.Badge));
        Assert.DoesNotContain(options, o => o.CanRun);
        Assert.All(Relocations, m => Assert.Equal(note, Option(options, m).Note));
    }

    [Fact]
    public void A_manual_choice_is_kept_and_the_automatic_one_follows_the_drive()
    {
        var manual = new MethodSelection(false, DriveMethod.FullZone);

        Assert.Equal(DriveMethod.FullZone, manual.For(Volume(MediaKind.Ssd), null));
        Assert.Equal(DriveMethod.Trim, MethodSelection.Automatic.For(Volume(MediaKind.Ssd), null));
        Assert.True(MethodSelection.Automatic.Auto);
        Assert.True(Option(StrategyPicker.Evaluate(Volume(MediaKind.Ssd), null), DriveMethod.FullZone).Relocates);
    }
}

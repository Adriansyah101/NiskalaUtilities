using Niskala.Optimizer.Drives;

namespace Niskala.Optimizer.Tests;

public sealed class PagingBlockTests
{
    public static TheoryData<int> Methods => [(int)ScanMethod.Folders, (int)ScanMethod.FileTable, (int)ScanMethod.FileRecords];

    private static FakeDisk Disk() => new FakeDisk(1_000)
        .Folder("Docs")
        .File("pagefile.sys", (500, 50))
        .File("hiberfil.sys", (600, 20))
        .File("swapfile.sys", (650, 4))
        .File(@"Docs\a.txt", (100, 20))
        .File("split.dat", (200, 5), (300, 5));

    private static FakeDisk For(FakeDisk disk, ScanMethod method)
    {
        disk.FileTable = method == ScanMethod.FileTable;
        disk.DirectRecords = method == ScanMethod.FileRecords;
        return disk;
    }

    private static DriveAnalysis Analyze(FakeDisk disk) => new DriveAnalyzer(disk).Analyze(disk.Volume, null, CancellationToken.None);

    [Theory]
    [MemberData(nameof(Methods))]
    public void Every_scan_method_marks_paging_hibernation_and_swap_files_apart_from_system_blocks(int method)
    {
        DriveAnalysis analysis = Analyze(For(Disk(), (ScanMethod)method));
        DriveSummary summary = analysis.Summary();

        Assert.Equal((ScanMethod)method, analysis.Method);
        Assert.Equal([new FreeRun(500, 50), new FreeRun(600, 20), new FreeRun(650, 4)], analysis.PagingRuns);
        Assert.Equal(74, analysis.Map.PagingTotal());
        Assert.Equal(74, summary.PagingClusters);
        Assert.True(summary.Protected >= 3);
        Assert.DoesNotContain(analysis.Files, f => ProtectedFiles.IsPagingName(f.Name));
        Assert.Equal(74, analysis.Map.Distribution().Single(s => s.State == ClusterState.Paging).Clusters);
        Assert.Equal(0, analysis.Map.Distribution().Single(s => s.State == ClusterState.System).Clusters);
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void A_paging_name_below_the_root_is_not_a_paging_block(int method)
    {
        FakeDisk disk = For(new FakeDisk(1_000).Folder("Backup").File(@"Backup\pagefile.sys", (10, 30)), (ScanMethod)method);

        DriveAnalysis analysis = Analyze(disk);

        Assert.Empty(analysis.PagingRuns);
        Assert.Equal(0, analysis.Summary().PagingClusters);
        Assert.Equal(0, analysis.Map.PagingTotal());
    }

    [Fact]
    public void The_cluster_map_draws_a_paging_cell_and_paging_never_counts_as_used()
    {
        DriveAnalysis analysis = Analyze(new FakeDisk(100).File("pagefile.sys", (0, 10)).File("a.dat", (50, 10)));

        ClusterState[] cells = analysis.Map.Summarize(10);

        Assert.Equal(ClusterState.Paging, cells[0]);
        Assert.Equal(ClusterState.Used, cells[5]);
        Assert.Equal(ClusterState.Free, cells[9]);
        Assert.Equal(ClusterState.Paging, DriveMap.Pick(100, 100, 100, 0, 0, paging: 80));
        Assert.Equal(ClusterState.Used, DriveMap.Pick(100, 100, 100, 0, 0, paging: 20));
        Assert.Equal(8, (int)ClusterState.Paging);
    }

    [Fact]
    public void The_distribution_lists_paging_once_and_still_adds_up_to_the_volume()
    {
        DriveAnalysis analysis = Analyze(Disk());
        IReadOnlyList<ClusterShare> shares = analysis.Map.Distribution();

        Assert.Equal(
            [ClusterState.Free, ClusterState.Used, ClusterState.Fragmented, ClusterState.Archive, ClusterState.Compressed, ClusterState.Folder, ClusterState.Paging, ClusterState.MftReserved, ClusterState.System],
            shares.Select(s => s.State));
        Assert.Equal(analysis.Map.Clusters, shares.Sum(s => s.Clusters));
        Assert.Equal(20, shares.Single(s => s.State == ClusterState.Used).Clusters);
    }

    [Fact]
    public void The_inspector_counts_paging_clusters_apart_from_folders_and_other_blocks()
    {
        FakeDisk disk = new FakeDisk(1_000).FolderIndex("Index", (300, 6)).File("pagefile.sys", (306, 8)).File("a.dat", (314, 4)).Reserve(320, 5);
        DriveAnalysis analysis = Analyze(disk);

        ClusterInspection inspection = ClusterInspector.Inspect(analysis, 300, 330, ClusterInspector.MaxRows, TestContext.Current.CancellationToken);

        Assert.Equal(8, inspection.PagingClusters);
        Assert.Equal(6, inspection.FolderClusters);
        Assert.Equal(5, inspection.OtherClusters);
        Assert.Equal(19, inspection.UnlistedClusters);
        Assert.Equal(1, inspection.TotalFiles);
    }

    [Theory]
    [InlineData("pagefile.sys", true)]
    [InlineData("\\HIBERFIL.SYS", true)]
    [InlineData("swapfile.sys", true)]
    [InlineData("Backup\\pagefile.sys", false)]
    [InlineData("pagefile.bak", false)]
    [InlineData("$MFT", false)]
    public void Only_the_three_root_files_are_paging_files(string relative, bool expected)
    {
        Assert.Equal(expected, ProtectedFiles.IsPagingFile(relative));
        Assert.Equal(3, ProtectedFiles.Paging.Count);
        Assert.All(ProtectedFiles.Paging, name => Assert.True(ProtectedFiles.IsProtectedName(name)));
    }

    [Fact]
    public void The_report_names_paging_bytes_and_colors_the_paging_share()
    {
        FakeDisk disk = Disk();
        DriveReport report = DriveReports.Build(disk.Volume, Analyze(disk), null, "0.3.6", DateTimeOffset.UnixEpoch);

        Assert.Equal(74 * 4096, report.Summary!.PagingBytes);
        Assert.Equal(74, report.Clusters.Single(c => c.State == ClusterState.Paging).Clusters);
        string html = DriveReports.ToHtml(report, new ReportText());
        Assert.Contains("Paging / swap", html, StringComparison.Ordinal);
    }

    [Fact]
    public void The_map_knows_its_free_space_fragments_from_the_bitmap_and_after_moves()
    {
        FakeDisk disk = new FakeDisk(1_000).File("a.dat", (100, 10), (300, 10)).File("b.dat", (500, 10));
        DriveAnalysis analysis = Analyze(disk);

        Assert.Equal(analysis.Summary().FreeFragments, analysis.Map.FreeFragments);
        Assert.Equal(analysis.Free.Count, analysis.Map.FreeFragments);
        Assert.Equal(DriveMap.UnknownFragments, new DriveMap(100).FreeFragments);

        new DriveDefragmenter(disk).Run(analysis, DefragMode.Consolidate, null, null, CancellationToken.None);

        Assert.Equal(analysis.Free.Count, analysis.Map.FreeFragments);
    }
}

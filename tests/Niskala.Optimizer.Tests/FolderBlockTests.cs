using Niskala.Optimizer.Drives;

namespace Niskala.Optimizer.Tests;

public sealed class FolderBlockTests
{
    private static FakeDisk Disk() => new FakeDisk(1_000)
        .Folder("Docs")
        .FolderIndex("Media", (300, 6), (900, 2))
        .File(@"Docs\a.txt", (100, 20))
        .File(@"Media\film.mkv", (150, 40))
        .File("split.dat", (200, 5), (600, 5));

    private static DriveAnalysis Analyze(FakeDisk disk) => new DriveAnalyzer(disk).Analyze(disk.Volume, null, CancellationToken.None);

    public static TheoryData<int> Methods => [(int)ScanMethod.Folders, (int)ScanMethod.FileTable, (int)ScanMethod.FileRecords];

    private static FakeDisk For(ScanMethod method)
    {
        FakeDisk disk = Disk();
        disk.FileTable = method == ScanMethod.FileTable;
        disk.DirectRecords = method == ScanMethod.FileRecords;
        return disk;
    }

    [Fact]
    public void Folder_blocks_win_a_cell_they_fill_and_never_count_as_used_files()
    {
        Assert.Equal(ClusterState.Folder, DriveMap.Pick(100, 100, 100, 0, 0, folder: 80));
        Assert.Equal(ClusterState.Used, DriveMap.Pick(100, 100, 100, 0, 0, folder: 20));
        Assert.Equal(ClusterState.Free, DriveMap.Pick(100, 10, 10, 0, 0, folder: 10));
        Assert.Equal(7, (int)ClusterState.Folder);
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public void Every_scan_method_owns_directory_index_clusters_as_folder(int method)
    {
        DriveAnalysis analysis = Analyze(For((ScanMethod)method));
        DriveSummary summary = analysis.Summary();

        Assert.Equal((ScanMethod)method, analysis.Method);
        Assert.Equal(8, analysis.Map.FolderTotal());
        Assert.Equal(8, summary.FolderClusters);
        Assert.True(summary.Folders >= 1);
        Assert.Equal([new FreeRun(300, 6), new FreeRun(900, 2)], analysis.FolderRuns);
        Assert.DoesNotContain(analysis.Files, f => f.Path.EndsWith("Media", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void The_cluster_map_draws_a_folder_cell_where_an_index_fills_it()
    {
        FakeDisk disk = new FakeDisk(100).FolderIndex("Index", (0, 10)).File("a.dat", (50, 10));
        DriveAnalysis analysis = Analyze(disk);

        ClusterState[] cells = analysis.Map.Summarize(10);

        Assert.Equal(ClusterState.Folder, cells[0]);
        Assert.Equal(ClusterState.Used, cells[5]);
        Assert.Equal(ClusterState.Free, cells[9]);
    }

    [Fact]
    public void The_distribution_lists_every_state_once_and_adds_up_to_the_volume()
    {
        DriveAnalysis analysis = Analyze(Disk());
        IReadOnlyList<ClusterShare> shares = analysis.Map.Distribution();

        Assert.Equal(
            [ClusterState.Free, ClusterState.Used, ClusterState.Fragmented, ClusterState.Archive, ClusterState.Compressed, ClusterState.Folder, ClusterState.Paging, ClusterState.MftReserved, ClusterState.System],
            shares.Select(s => s.State));
        Assert.Equal(analysis.Map.Clusters, shares.Sum(s => s.Clusters));
        Assert.Equal(8, shares.Single(s => s.State == ClusterState.Folder).Clusters);
        Assert.Equal(10, shares.Single(s => s.State == ClusterState.Fragmented).Clusters);
        Assert.Equal(20, shares.Single(s => s.State == ClusterState.Used).Clusters);
        Assert.Equal(40, shares.Single(s => s.State == ClusterState.Archive).Clusters);
        Assert.All(shares, s => Assert.True(s.Clusters >= 0));
    }

    [Fact]
    public void The_inspector_counts_folder_clusters_apart_from_other_unlisted_clusters()
    {
        FakeDisk disk = new FakeDisk(1_000).FolderIndex("Index", (300, 6)).File("a.dat", (310, 4)).Reserve(320, 5);
        DriveAnalysis analysis = Analyze(disk);

        ClusterInspection inspection = ClusterInspector.Inspect(analysis, 300, 330, ClusterInspector.MaxRows, TestContext.Current.CancellationToken);

        Assert.Equal(6, inspection.FolderClusters);
        Assert.Equal(11, inspection.UnlistedClusters);
        Assert.Equal(5, inspection.OtherClusters);
        Assert.Equal(1, inspection.TotalFiles);
        Assert.Equal(15, inspection.UsedClusters);
        Assert.False(inspection.IsEmpty);
    }

    [Fact]
    public void A_block_without_folders_reports_none()
    {
        DriveAnalysis analysis = Analyze(new FakeDisk(1_000).File("a.dat", (0, 10)));

        ClusterInspection inspection = ClusterInspector.Inspect(analysis, 0, 100, ClusterInspector.MaxRows, TestContext.Current.CancellationToken);

        Assert.Equal(0, inspection.FolderClusters);
        Assert.Equal(0, analysis.Summary().Folders);
        Assert.Empty(analysis.FolderRuns);
    }
}

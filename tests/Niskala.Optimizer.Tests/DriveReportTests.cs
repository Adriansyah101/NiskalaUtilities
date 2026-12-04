using System.Text;
using Niskala.Core.Safety;
using Niskala.Optimizer.Drives;

namespace Niskala.Optimizer.Tests;

public sealed class DriveReportTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 4, 9, 30, 0, TimeSpan.Zero);

    private static readonly DriveHealth Worn = new(
        HealthSource.Ata,
        HealthWarning.ReallocatedSectors | HealthWarning.AttributeFailing,
        41,
        12_000,
        null,
        null,
        Protocol: HealthProtocol.Sata,
        Model: "Disk <A&B>",
        Attributes: [new AtaAttribute(5, 90, 90, 36, 12), new AtaAttribute(197, 30, 30, 40, 3)],
        ReallocatedSectors: 12,
        PendingSectors: 0,
        UncorrectableSectors: 0);

    private static FakeDisk Disk() => new FakeDisk(1_000)
        .FolderIndex("Index", (900, 4))
        .File("whole.txt", (0, 40))
        .File("two.dat", (100, 5), (500, 5))
        .File("three.dat", (200, 2), (300, 2), (400, 2))
        .File(@"Index\<odd>&name.txt", (600, 3), (700, 3));

    private static DriveAnalysis Analyze(FakeDisk disk) => new DriveAnalyzer(disk).Analyze(disk.Volume, null, CancellationToken.None);

    private static DriveReport Report(int topFiles = DriveReports.MostFragmentedRows)
    {
        FakeDisk disk = Disk();
        return DriveReports.Build(disk.Volume, Analyze(disk), Worn, "0.3.5", Created, topFiles);
    }

    [Fact]
    public void A_report_holds_the_volume_summary_distribution_worst_files_and_attributes()
    {
        DriveReport report = Report();

        Assert.Equal((DriveReports.Product, "0.3.5", Created), (report.Product, report.Version, report.CreatedAt));
        Assert.Equal("X:", report.Volume.Drive);
        Assert.NotNull(report.Summary);
        Assert.Equal(3, report.Summary.FragmentedFiles);
        Assert.Equal(4 * 4096, report.Summary.FolderBytes);
        Assert.Equal(9, report.Clusters.Count);
        Assert.Equal(1_000, report.Clusters.Sum(c => c.Clusters));
        Assert.Equal(100, report.Clusters.Sum(c => c.Percent), 1);
        Assert.Equal(["three.dat", "two.dat", "<odd>&name.txt"], report.MostFragmented.Select(f => Path.GetFileName(f.Path)));
        Assert.NotNull(report.Health);
        Assert.Equal(HealthStatus.Warning, report.Health.Status);
        Assert.Equal([HealthWarning.ReallocatedSectors, HealthWarning.AttributeFailing], report.Health.Warnings);
        Assert.Equal([(byte)5, (byte)197], report.Health.Attributes.Select(a => a.Id));
        Assert.Equal([false, true], report.Health.Attributes.Select(a => a.Failing));
    }

    [Fact]
    public void The_worst_file_list_is_capped()
    {
        Assert.Single(Report(topFiles: 1).MostFragmented);
        Assert.Empty(Report(topFiles: 0).MostFragmented);
    }

    [Fact]
    public void An_unanalyzed_drive_without_health_data_still_gives_a_volume_report()
    {
        DriveVolume volume = new FakeDisk(1_000, MediaKind.Ssd).Volume;
        DriveReport report = DriveReports.Build(volume, null, DriveHealth.NotRead, "0.3.5", Created);

        Assert.Null(report.Summary);
        Assert.Empty(report.Clusters);
        Assert.Empty(report.MostFragmented);
        Assert.Null(report.Health);
        string html = DriveReports.ToHtml(report, new ReportText());
        Assert.Contains(new ReportText().NotAnalyzed, html, StringComparison.Ordinal);
        Assert.Contains(new ReportText().NoHealth, html, StringComparison.Ordinal);
    }

    [Fact]
    public void Json_uses_camel_case_and_enum_names_and_reads_back_the_same()
    {
        DriveReport report = Report();
        string json = DriveReports.Render(report, ReportFormat.Json);

        Assert.Contains("\"product\": \"Niskala Utilities\"", json, StringComparison.Ordinal);
        Assert.Contains("\"state\": \"Folder\"", json, StringComparison.Ordinal);
        Assert.Contains("\"media\": \"Hdd\"", json, StringComparison.Ordinal);
        Assert.Contains("\"status\": \"Warning\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"threshold\": null", json, StringComparison.Ordinal);
        DriveReport? back = DriveReports.FromJson(json);
        Assert.NotNull(back);
        Assert.Equal(json, DriveReports.ToJson(back));
    }

    [Fact]
    public void Html_is_self_contained_encoded_and_has_every_section()
    {
        var text = new ReportText();
        string html = DriveReports.Render(Report(), ReportFormat.Html);

        Assert.StartsWith("<!DOCTYPE html>", html, StringComparison.Ordinal);
        foreach (string section in (string[])[text.VolumeSection, text.ClustersSection, text.FilesSection, text.HealthSection])
        {
            Assert.Contains($"<h2>{section}</h2>", html, StringComparison.Ordinal);
        }

        Assert.Contains($"<h3>{text.AttributesSection}</h3>", html, StringComparison.Ordinal);
        Assert.Contains("&lt;odd&gt;&amp;name.txt", html, StringComparison.Ordinal);
        Assert.Contains("Disk &lt;A&amp;B&gt;", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<odd>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<!--", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("http://", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("https://", html, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(4, html.Split("class=\"warn\"").Length - 1);
    }

    [Fact]
    public void Html_uses_the_given_labels_and_language()
    {
        var text = new ReportText { Title = "Laporan drive", Language = "id", VolumeSection = "Ringkasan volume" };
        string html = DriveReports.ToHtml(Report(), text);

        Assert.Contains("<html lang=\"id\">", html, StringComparison.Ordinal);
        Assert.Contains("<title>Laporan drive &#183; X:</title>", html, StringComparison.Ordinal);
        Assert.Contains("<h2>Ringkasan volume</h2>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("report.html", true, ReportFormat.Html)]
    [InlineData("REPORT.HTM", true, ReportFormat.Html)]
    [InlineData("report.Json", true, ReportFormat.Json)]
    [InlineData("report.txt", false, ReportFormat.Html)]
    [InlineData("report", false, ReportFormat.Html)]
    public void Only_html_and_json_names_are_reports(string name, bool accepted, ReportFormat format)
    {
        Assert.Equal(accepted, DriveReports.HasReportExtension(name));
        Assert.Equal(format, DriveReports.FormatFor(name));
    }

    [Fact]
    public void Saving_writes_utf8_without_a_bom_and_replaces_an_older_report()
    {
        using var sandbox = new Sandbox();
        string path = Path.Combine(sandbox.Folder, "drive.html");
        File.WriteAllText(path, "old");

        ReportSaveResult result = DriveReports.Save(path, "<p>ä</p>", PathGuard.ForCurrentMachine());

        Assert.True(result.Saved);
        byte[] bytes = File.ReadAllBytes(path);
        Assert.Equal(Encoding.UTF8.GetBytes("<p>ä</p>"), bytes);
        Assert.Single(Directory.GetFiles(sandbox.Folder));
    }

    [Fact]
    public void Saving_refuses_a_wrong_extension_without_writing()
    {
        using var sandbox = new Sandbox();
        string path = Path.Combine(sandbox.Folder, "drive.exe");

        ReportSaveResult result = DriveReports.Save(path, "x", PathGuard.ForCurrentMachine());

        Assert.Equal(ReportSaveOutcome.WrongExtension, result.Outcome);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Saving_into_a_protected_system_folder_is_refused_by_the_path_guard()
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "niskala-report-test.html");

        ReportSaveResult result = DriveReports.Save(path, "x", PathGuard.ForCurrentMachine());

        Assert.Equal(ReportSaveOutcome.Refused, result.Outcome);
        Assert.NotEqual(PathVerdict.Allowed, result.Verdict);
        Assert.False(File.Exists(path));
    }
}

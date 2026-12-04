using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Niskala.Core.Safety;

namespace Niskala.Optimizer.Drives;

public enum ReportFormat
{
    Html,
    Json,
}

public enum ReportSaveOutcome
{
    Saved,
    Refused,
    WrongExtension,
    Failed,
}

public sealed record ReportVolume(string Drive, string Label, string FileSystem, MediaKind Media, StorageBus Bus, long TotalBytes, long FreeBytes, long BytesPerCluster, bool TrimSupported);

public sealed record ReportSummary(
    DateTimeOffset AnalyzedAt,
    ScanMethod Method,
    long TotalClusters,
    long FreeClusters,
    int Files,
    int FragmentedFiles,
    long ExcessFragments,
    double FragmentedPercent,
    int FreeFragments,
    long LargestFreeBytes,
    int CompressedFiles,
    long ReservedBytes,
    int Folders,
    long FolderBytes,
    DriveAssessment Assessment,
    long PagingBytes = 0);

public sealed record ReportShare(ClusterState State, long Clusters, long Bytes, double Percent);

public sealed record ReportFile(string Path, int Fragments, long Size);

public sealed record ReportAttribute(byte Id, int Current, int Worst, int? Threshold, long Raw, bool Failing);

public sealed record ReportHealth(
    HealthStatus Status,
    IReadOnlyList<HealthWarning> Warnings,
    int? TemperatureCelsius,
    long? PowerOnHours,
    int? LifeUsedPercent,
    int? AvailableSparePercent,
    HealthProtocol Protocol,
    bool Bridged,
    string? Bridge,
    string? Model,
    long? ReallocatedSectors,
    long? PendingSectors,
    long? UncorrectableSectors,
    IReadOnlyList<ReportAttribute> Attributes);

public sealed record DriveReport(
    string Product,
    string Version,
    DateTimeOffset CreatedAt,
    ReportVolume Volume,
    ReportSummary? Summary,
    IReadOnlyList<ReportShare> Clusters,
    IReadOnlyList<ReportFile> MostFragmented,
    ReportHealth? Health);

public sealed record ReportSaveResult(ReportSaveOutcome Outcome, string Path, PathVerdict Verdict = PathVerdict.Allowed, string? Error = null)
{
    public bool Saved => Outcome == ReportSaveOutcome.Saved;
}

public sealed record ReportText
{
    public string Title { get; init; } = "Drive report";
    public string CreatedBy { get; init; } = "Created by";
    public string Created { get; init; } = "Created";
    public string VolumeSection { get; init; } = "Volume summary";
    public string ClustersSection { get; init; } = "Cluster distribution";
    public string FilesSection { get; init; } = "Most fragmented files";
    public string HealthSection { get; init; } = "S.M.A.R.T. health";
    public string AttributesSection { get; init; } = "S.M.A.R.T. attributes";
    public string NotAnalyzed { get; init; } = "This drive has not been analyzed in this session; analyze it to add the cluster distribution and fragmented files.";
    public string NoHealth { get; init; } = "The drive did not report S.M.A.R.T. data.";
    public string NoFragmented { get; init; } = "No fragmented files were found.";
    public string Label { get; init; } = "Label";
    public string FileSystem { get; init; } = "File system";
    public string Media { get; init; } = "Media";
    public string Capacity { get; init; } = "Capacity";
    public string Free { get; init; } = "Free space";
    public string ClusterSize { get; init; } = "Cluster size";
    public string Trim { get; init; } = "TRIM";
    public string Analyzed { get; init; } = "Analyzed";
    public string Files { get; init; } = "Total files";
    public string FragmentedFiles { get; init; } = "Fragmented files";
    public string Fragmentation { get; init; } = "Fragmented data";
    public string ExcessFragments { get; init; } = "Excess fragments";
    public string FreeFragments { get; init; } = "Free-space fragments";
    public string LargestFree { get; init; } = "Largest free block";
    public string Compressed { get; init; } = "Compressed files";
    public string Reserved { get; init; } = "MFT / metadata reserved";
    public string Folders { get; init; } = "Folders";
    public string Paging { get; init; } = "Paging / swap";
    public string Assessment { get; init; } = "Assessment";
    public string State { get; init; } = "State";
    public string Clusters { get; init; } = "Clusters";
    public string Size { get; init; } = "Size";
    public string Share { get; init; } = "Share";
    public string File { get; init; } = "File";
    public string Fragments { get; init; } = "Fragments";
    public string Status { get; init; } = "Physical health";
    public string Warnings { get; init; } = "Attention";
    public string Temperature { get; init; } = "Temperature";
    public string PowerOnHours { get; init; } = "Power-on hours";
    public string LifeUsed { get; init; } = "Life used";
    public string Spare { get; init; } = "Available spare";
    public string Interface { get; init; } = "Interface";
    public string Model { get; init; } = "Model";
    public string Sectors { get; init; } = "Reallocated / pending / uncorrectable";
    public string AttributeId { get; init; } = "ID";
    public string Attribute { get; init; } = "Attribute";
    public string Current { get; init; } = "Current";
    public string Worst { get; init; } = "Worst";
    public string Threshold { get; init; } = "Threshold";
    public string Raw { get; init; } = "Raw";
    public string Ok { get; init; } = "OK";
    public string Failing { get; init; } = "Failing";
    public string Yes { get; init; } = "Yes";
    public string No { get; init; } = "No";
    public string Empty { get; init; } = "—";
    public string Language { get; init; } = "en";
    public Func<long, string> Bytes { get; init; } = ReportFormatting.Bytes;
    public Func<long, string> Number { get; init; } = ReportFormatting.Number;
    public Func<double, string> Percent { get; init; } = ReportFormatting.Percent;
    public Func<DateTimeOffset, string> When { get; init; } = ReportFormatting.When;
    public Func<ClusterState, string> StateName { get; init; } = s => s.ToString();
    public Func<MediaKind, string> MediaName { get; init; } = m => m.ToString();
    public Func<DriveAssessment, string> AssessmentName { get; init; } = a => a.ToString();
    public Func<HealthStatus, string> HealthName { get; init; } = s => s.ToString();
    public Func<HealthWarning, string> WarningName { get; init; } = w => w.ToString();
    public Func<byte, string> AttributeName { get; init; } = id => id.ToString(CultureInfo.InvariantCulture);
    public Func<ReportHealth, string> InterfaceName { get; init; } = h => h.Bridged ? $"{h.Protocol} · USB {h.Bridge}".TrimEnd() : h.Protocol.ToString();
}

public static class ReportFormatting
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB", "PB"];

    public static string Bytes(long bytes)
    {
        double value = Math.Max(0, bytes);
        int unit = 0;
        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{bytes} B")
            : string.Create(CultureInfo.InvariantCulture, $"{value:0.0} {Units[unit]}");
    }

    public static string Number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

    public static string Percent(double value) => string.Create(CultureInfo.InvariantCulture, $"{Math.Round(value, 1):0.#}%");

    public static string When(DateTimeOffset time) => time.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture);
}

public static class DriveReports
{
    public const string Product = "Niskala Utilities";
    public const int MostFragmentedRows = 50;
    public const string HtmlExtension = ".html";
    public const string HtmlShortExtension = ".htm";
    public const string JsonExtension = ".json";

    private static readonly HealthWarning[] WarningOrder = Enum.GetValues<HealthWarning>().Where(w => w != HealthWarning.None).ToArray();

    public static DriveReport Build(DriveVolume volume, DriveAnalysis? analysis, DriveHealth? health, string version, DateTimeOffset now, int topFiles = MostFragmentedRows)
    {
        ArgumentNullException.ThrowIfNull(volume);
        ArgumentNullException.ThrowIfNull(version);
        long cluster = Math.Max(1, volume.BytesPerCluster);
        var drive = new ReportVolume(volume.Name, volume.Label, volume.FileSystem, volume.Media, volume.Bus, volume.TotalBytes, volume.FreeBytes, volume.BytesPerCluster, volume.TrimSupported);
        ReportSummary? summary = null;
        ReportShare[] shares = [];
        ReportFile[] files = [];
        if (analysis is not null)
        {
            DriveSummary facts = analysis.Summary();
            summary = new ReportSummary(
                analysis.AnalyzedAt,
                analysis.Method,
                facts.TotalClusters,
                facts.FreeClusters,
                facts.Files,
                facts.FragmentedFiles,
                facts.ExcessFragments,
                Math.Round(facts.FragmentedPercent, 2),
                facts.FreeFragments,
                facts.LargestFreeClusters * cluster,
                facts.CompressedFiles,
                facts.ReservedClusters * cluster,
                facts.Folders,
                facts.FolderClusters * cluster,
                DriveAssessor.Assess(facts, volume.Media),
                facts.PagingClusters * cluster);
            long total = Math.Max(1, analysis.Map.Clusters);
            shares = [.. analysis.Map.Distribution().Select(s => new ReportShare(s.State, s.Clusters, s.Clusters * cluster, Math.Round(s.Clusters * 100.0 / total, 2)))];
            files =
            [
                .. analysis.Fragmented
                    .OrderByDescending(f => f.Fragments)
                    .ThenByDescending(f => f.Size)
                    .ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase)
                    .Take(Math.Max(0, topFiles))
                    .Select(f => new ReportFile(f.Path, f.Fragments, f.Size)),
            ];
        }

        return new DriveReport(Product, version, now, drive, summary, shares, files, health is { HasData: true } ? Health(health) : null);
    }

    public static ReportFormat FormatFor(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return string.Equals(Path.GetExtension(path), JsonExtension, StringComparison.OrdinalIgnoreCase) ? ReportFormat.Json : ReportFormat.Html;
    }

    public static bool HasReportExtension(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        string extension = Path.GetExtension(path);
        return extension.Equals(HtmlExtension, StringComparison.OrdinalIgnoreCase)
            || extension.Equals(HtmlShortExtension, StringComparison.OrdinalIgnoreCase)
            || extension.Equals(JsonExtension, StringComparison.OrdinalIgnoreCase);
    }

    public static string Render(DriveReport report, ReportFormat format, ReportText? text = null) =>
        format == ReportFormat.Json ? ToJson(report) : ToHtml(report, text ?? new ReportText());

    public static string ToJson(DriveReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return JsonSerializer.Serialize(report, DriveReportJsonContext.Default.DriveReport);
    }

    public static DriveReport? FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return JsonSerializer.Deserialize(json, DriveReportJsonContext.Default.DriveReport);
    }

    public static string ToHtml(DriveReport report, ReportText text)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(text);
        var html = new StringBuilder(16 * 1024);
        string title = $"{text.Title} · {report.Volume.Drive}";
        html.Append("<!DOCTYPE html>\n<html lang=\"").Append(Encode(text.Language)).Append("\">\n<head>\n<meta charset=\"utf-8\">\n");
        html.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        html.Append("<meta name=\"generator\" content=\"").Append(Encode($"{report.Product} {report.Version}")).Append("\">\n");
        html.Append("<title>").Append(Encode(title)).Append("</title>\n<style>\n").Append(Style).Append("</style>\n</head>\n<body>\n<main>\n");
        html.Append("<header><h1>").Append(Encode(title)).Append("</h1><p class=\"muted\">")
            .Append(Encode($"{text.CreatedBy} {report.Product} {report.Version} · {text.Created} {text.When(report.CreatedAt)}"))
            .Append("</p></header>\n");
        AppendVolume(html, report, text);
        AppendClusters(html, report, text);
        AppendFiles(html, report, text);
        AppendHealth(html, report, text);
        html.Append("</main>\n</body>\n</html>\n");
        return html.ToString();
    }

    public static ReportSaveResult Save(string path, string content, PathGuard guard)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(guard);
        if (!HasReportExtension(path))
        {
            return new ReportSaveResult(ReportSaveOutcome.WrongExtension, path);
        }

        PathDecision decision = guard.Check(path);
        if (!decision.IsAllowed || (decision.Exists && decision.IsReparsePoint))
        {
            return new ReportSaveResult(ReportSaveOutcome.Refused, path, decision.IsAllowed ? PathVerdict.ProtectedSelf : decision.Verdict);
        }

        string target = decision.CanonicalPath ?? decision.NormalizedPath ?? path;
        string temp = $"{target}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temp, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(temp, target, overwrite: true);
            return new ReportSaveResult(ReportSaveOutcome.Saved, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(temp);
            return new ReportSaveResult(ReportSaveOutcome.Failed, target, Error: ex.Message);
        }
    }

    private static ReportHealth Health(DriveHealth health) => new(
        health.Status,
        [.. WarningOrder.Where(w => health.Warnings.HasFlag(w))],
        health.TemperatureCelsius,
        health.PowerOnHours,
        health.LifeUsedPercent,
        health.AvailableSparePercent,
        health.Protocol,
        health.Bridged,
        health.Bridge,
        health.Model,
        health.ReallocatedSectors,
        health.PendingSectors,
        health.UncorrectableSectors,
        [.. health.Table.Select(a => new ReportAttribute(a.Id, a.Current, a.Worst, a.Threshold, a.Raw, a.Failing))]);

    private static void AppendVolume(StringBuilder html, DriveReport report, ReportText text)
    {
        ReportVolume volume = report.Volume;
        var rows = new List<(string Label, string Value)>
        {
            (text.Label, string.IsNullOrWhiteSpace(volume.Label) ? text.Empty : volume.Label),
            (text.FileSystem, volume.FileSystem),
            (text.Media, text.MediaName(volume.Media)),
            (text.Capacity, text.Bytes(volume.TotalBytes)),
            (text.Free, text.Bytes(volume.FreeBytes)),
            (text.ClusterSize, text.Bytes(volume.BytesPerCluster)),
            (text.Trim, volume.TrimSupported ? text.Yes : text.No),
        };
        if (report.Summary is { } summary)
        {
            rows.Add((text.Analyzed, text.When(summary.AnalyzedAt)));
            rows.Add((text.Files, text.Number(summary.Files)));
            rows.Add((text.FragmentedFiles, text.Number(summary.FragmentedFiles)));
            rows.Add((text.Fragmentation, text.Percent(summary.FragmentedPercent)));
            rows.Add((text.Assessment, text.AssessmentName(summary.Assessment)));
            rows.Add((text.ExcessFragments, text.Number(summary.ExcessFragments)));
            rows.Add((text.FreeFragments, text.Number(summary.FreeFragments)));
            rows.Add((text.LargestFree, text.Bytes(summary.LargestFreeBytes)));
            rows.Add((text.Compressed, text.Number(summary.CompressedFiles)));
            rows.Add((text.Reserved, text.Bytes(summary.ReservedBytes)));
            rows.Add((text.Folders, $"{text.Number(summary.Folders)} · {text.Bytes(summary.FolderBytes)}"));
            rows.Add((text.Paging, text.Bytes(summary.PagingBytes)));
        }

        html.Append("<section><h2>").Append(Encode(text.VolumeSection)).Append("</h2>\n<table class=\"facts\">\n");
        foreach ((string label, string value) in rows)
        {
            html.Append("<tr><th scope=\"row\">").Append(Encode(label)).Append("</th><td>").Append(Encode(value)).Append("</td></tr>\n");
        }

        html.Append("</table>\n");
        if (report.Summary is null)
        {
            html.Append("<p class=\"muted\">").Append(Encode(text.NotAnalyzed)).Append("</p>\n");
        }

        html.Append("</section>\n");
    }

    private static void AppendClusters(StringBuilder html, DriveReport report, ReportText text)
    {
        if (report.Clusters.Count == 0)
        {
            return;
        }

        html.Append("<section><h2>").Append(Encode(text.ClustersSection)).Append("</h2>\n<div class=\"bar\" role=\"img\" aria-label=\"").Append(Encode(text.ClustersSection)).Append("\">");
        foreach (ReportShare share in report.Clusters.Where(s => s.Clusters > 0))
        {
            html.Append("<span style=\"width:").Append(share.Percent.ToString("0.###", CultureInfo.InvariantCulture)).Append("%;background:").Append(Color(share.State))
                .Append("\" title=\"").Append(Encode($"{text.StateName(share.State)} {text.Percent(share.Percent)}")).Append("\"></span>");
        }

        html.Append("</div>\n<table>\n<thead><tr><th scope=\"col\">").Append(Encode(text.State)).Append("</th><th scope=\"col\" class=\"num\">").Append(Encode(text.Clusters))
            .Append("</th><th scope=\"col\" class=\"num\">").Append(Encode(text.Size)).Append("</th><th scope=\"col\" class=\"num\">").Append(Encode(text.Share)).Append("</th></tr></thead>\n<tbody>\n");
        foreach (ReportShare share in report.Clusters)
        {
            html.Append("<tr><td><i class=\"swatch\" style=\"background:").Append(Color(share.State)).Append("\"></i>").Append(Encode(text.StateName(share.State)))
                .Append("</td><td class=\"num\">").Append(Encode(text.Number(share.Clusters)))
                .Append("</td><td class=\"num\">").Append(Encode(text.Bytes(share.Bytes)))
                .Append("</td><td class=\"num\">").Append(Encode(text.Percent(share.Percent))).Append("</td></tr>\n");
        }

        html.Append("</tbody>\n</table>\n</section>\n");
    }

    private static void AppendFiles(StringBuilder html, DriveReport report, ReportText text)
    {
        if (report.Summary is null)
        {
            return;
        }

        html.Append("<section><h2>").Append(Encode(text.FilesSection)).Append("</h2>\n");
        if (report.MostFragmented.Count == 0)
        {
            html.Append("<p class=\"muted\">").Append(Encode(text.NoFragmented)).Append("</p>\n</section>\n");
            return;
        }

        html.Append("<table>\n<thead><tr><th scope=\"col\">").Append(Encode(text.File)).Append("</th><th scope=\"col\" class=\"num\">").Append(Encode(text.Fragments))
            .Append("</th><th scope=\"col\" class=\"num\">").Append(Encode(text.Size)).Append("</th></tr></thead>\n<tbody>\n");
        foreach (ReportFile file in report.MostFragmented)
        {
            html.Append("<tr><td class=\"path\">").Append(Encode(file.Path)).Append("</td><td class=\"num\">").Append(Encode(text.Number(file.Fragments)))
                .Append("</td><td class=\"num\">").Append(Encode(text.Bytes(file.Size))).Append("</td></tr>\n");
        }

        html.Append("</tbody>\n</table>\n</section>\n");
    }

    private static void AppendHealth(StringBuilder html, DriveReport report, ReportText text)
    {
        html.Append("<section><h2>").Append(Encode(text.HealthSection)).Append("</h2>\n");
        if (report.Health is not { } health)
        {
            html.Append("<p class=\"muted\">").Append(Encode(text.NoHealth)).Append("</p>\n</section>\n");
            return;
        }

        var rows = new List<(string Label, string Value, bool Warn)>
        {
            (text.Status, text.HealthName(health.Status), health.Status == HealthStatus.Warning),
        };
        if (health.Warnings.Count > 0)
        {
            rows.Add((text.Warnings, string.Join(", ", health.Warnings.Select(text.WarningName)), true));
        }

        if (health.TemperatureCelsius is { } temperature)
        {
            rows.Add((text.Temperature, string.Create(CultureInfo.InvariantCulture, $"{temperature} °C"), false));
        }

        if (health.PowerOnHours is { } hours)
        {
            rows.Add((text.PowerOnHours, text.Number(hours), false));
        }

        if (health.LifeUsedPercent is { } used)
        {
            rows.Add((text.LifeUsed, text.Percent(used), false));
        }

        if (health.AvailableSparePercent is { } spare)
        {
            rows.Add((text.Spare, text.Percent(spare), false));
        }

        if (health.ReallocatedSectors is not null || health.PendingSectors is not null || health.UncorrectableSectors is not null)
        {
            rows.Add((text.Sectors, $"{Count(health.ReallocatedSectors)} / {Count(health.PendingSectors)} / {Count(health.UncorrectableSectors)}", (health.PendingSectors ?? 0) > 0 || (health.ReallocatedSectors ?? 0) > 0));
        }

        rows.Add((text.Interface, text.InterfaceName(health), false));
        if (health.Model is { Length: > 0 } model)
        {
            rows.Add((text.Model, model, false));
        }

        html.Append("<table class=\"facts\">\n");
        foreach ((string label, string value, bool warn) in rows)
        {
            html.Append("<tr").Append(warn ? " class=\"warn\"" : string.Empty).Append("><th scope=\"row\">").Append(Encode(label)).Append("</th><td>").Append(Encode(value)).Append("</td></tr>\n");
        }

        html.Append("</table>\n");
        if (health.Attributes.Count > 0)
        {
            html.Append("<h3>").Append(Encode(text.AttributesSection)).Append("</h3>\n<table>\n<thead><tr><th scope=\"col\">").Append(Encode(text.AttributeId))
                .Append("</th><th scope=\"col\">").Append(Encode(text.Attribute))
                .Append("</th><th scope=\"col\" class=\"num\">").Append(Encode(text.Current))
                .Append("</th><th scope=\"col\" class=\"num\">").Append(Encode(text.Worst))
                .Append("</th><th scope=\"col\" class=\"num\">").Append(Encode(text.Threshold))
                .Append("</th><th scope=\"col\" class=\"num\">").Append(Encode(text.Raw))
                .Append("</th><th scope=\"col\">").Append(Encode(text.Status)).Append("</th></tr></thead>\n<tbody>\n");
            foreach (ReportAttribute attribute in health.Attributes)
            {
                html.Append("<tr").Append(attribute.Failing ? " class=\"warn\"" : string.Empty).Append("><td class=\"mono\">")
                    .Append(attribute.Id.ToString("X2", CultureInfo.InvariantCulture))
                    .Append("</td><td>").Append(Encode(text.AttributeName(attribute.Id)))
                    .Append("</td><td class=\"num\">").Append(Encode(text.Number(attribute.Current)))
                    .Append("</td><td class=\"num\">").Append(Encode(text.Number(attribute.Worst)))
                    .Append("</td><td class=\"num\">").Append(Encode(attribute.Threshold is { } threshold ? text.Number(threshold) : text.Empty))
                    .Append("</td><td class=\"num\">").Append(Encode(text.Number(attribute.Raw)))
                    .Append("</td><td>").Append(Encode(attribute.Failing ? text.Failing : text.Ok)).Append("</td></tr>\n");
            }

            html.Append("</tbody>\n</table>\n");
        }

        html.Append("</section>\n");

        string Count(long? value) => value is { } number ? text.Number(number) : text.Empty;
    }

    private static string Color(ClusterState state) => state switch
    {
        ClusterState.Free => "#DFE2E9",
        ClusterState.Used => "#3E63D4",
        ClusterState.Fragmented => "#CF3439",
        ClusterState.Archive => "#7650C8",
        ClusterState.MftReserved => "#B07A12",
        ClusterState.Compressed => "#138A7A",
        ClusterState.Folder => "#4E8A1E",
        ClusterState.Paging => "#B8487E",
        _ => "#6F7484",
    };

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private const string Style = """
        :root{color-scheme:light;font-family:"Segoe UI",system-ui,sans-serif;color:#1B2230;background:#F4F6FA}
        body{margin:0}
        main{max-width:1080px;margin:0 auto;padding:32px 24px 48px}
        header{margin-bottom:24px}
        h1{font-size:26px;margin:0 0 4px}
        h2{font-size:18px;margin:0 0 12px}
        h3{font-size:15px;margin:20px 0 8px}
        section{background:#FFFFFF;border:1px solid #DDE2EC;border-radius:10px;padding:18px 20px;margin-bottom:16px}
        table{width:100%;border-collapse:collapse;font-size:13px}
        th,td{text-align:left;padding:6px 8px;border-bottom:1px solid #E7EAF1;vertical-align:top}
        thead th{color:#5B6475;font-weight:600}
        table.facts th{width:38%;color:#5B6475;font-weight:600}
        .num{text-align:right;font-variant-numeric:tabular-nums}
        .mono{font-family:Consolas,monospace}
        .path{word-break:break-all}
        .muted{color:#5B6475;font-size:13px}
        tr.warn td,tr.warn th{background:#FFF4D6;color:#7A4B00}
        .bar{display:flex;height:18px;border-radius:6px;overflow:hidden;margin-bottom:12px;background:#DFE2E9}
        .bar span{display:block;height:100%}
        .swatch{display:inline-block;width:10px;height:10px;border-radius:2px;margin-right:8px;vertical-align:middle}

        """;
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true,
    WriteIndented = true)]
[JsonSerializable(typeof(DriveReport))]
internal sealed partial class DriveReportJsonContext : JsonSerializerContext;

using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Niskala.Core.Safety;

namespace Niskala.Scanner.Inventory;

public enum ExportFormat
{
    Csv,
    Json,
    Html,
}

public enum ExportSaveOutcome
{
    Saved,
    Refused,
    WrongExtension,
    Failed,
}

public sealed record ExportSaveResult(ExportSaveOutcome Outcome, string Path, string? Error = null)
{
    public bool Saved => Outcome == ExportSaveOutcome.Saved;
}

public sealed record ExportRow(string Name, string? Version, string? Publisher, DateOnly? InstallDate, long? SizeBytes, string Source);

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(ExportDocument))]
internal sealed partial class InventoryExportJsonContext : JsonSerializerContext;

internal sealed record ExportDocument(string Generator, DateTimeOffset ExportedAt, IReadOnlyList<ExportRow> Apps);

public static class InventoryExport
{
    public const string Generator = "Niskala Utilities";

    private static readonly string[] Header = ["Name", "Version", "Publisher", "Install Date", "Size (bytes)", "Source"];
    private static readonly char[] FormulaStarts = ['=', '+', '-', '@', '\t', '\r'];

    public static string Extension(ExportFormat format) => format switch
    {
        ExportFormat.Json => ".json",
        ExportFormat.Html => ".html",
        _ => ".csv",
    };

    public static ExportFormat? FormatFor(string? path) => Path.GetExtension(path)?.ToUpperInvariant() switch
    {
        ".CSV" => ExportFormat.Csv,
        ".JSON" => ExportFormat.Json,
        ".HTML" or ".HTM" => ExportFormat.Html,
        _ => null,
    };

    public static string Render(IReadOnlyList<ExportRow> rows, ExportFormat format, DateTimeOffset exportedAt)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return format switch
        {
            ExportFormat.Json => JsonSerializer.Serialize(new ExportDocument(Generator, exportedAt, rows), InventoryExportJsonContext.Default.ExportDocument),
            ExportFormat.Html => Html(rows, exportedAt),
            _ => Csv(rows),
        };
    }

    public static ExportSaveResult Save(string path, IReadOnlyList<ExportRow> rows, DateTimeOffset exportedAt, PathGuard guard)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(guard);
        if (FormatFor(path) is not { } format)
        {
            return new ExportSaveResult(ExportSaveOutcome.WrongExtension, path);
        }

        PathDecision decision = guard.Check(path);
        if (!decision.IsAllowed || (decision.Exists && decision.IsReparsePoint))
        {
            return new ExportSaveResult(ExportSaveOutcome.Refused, path);
        }

        string target = decision.CanonicalPath ?? decision.NormalizedPath ?? path;
        string temporary = $"{target}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporary, Render(rows, format, exportedAt), new UTF8Encoding(encoderShouldEmitUTF8Identifier: format == ExportFormat.Csv));
            File.Move(temporary, target, overwrite: true);
            return new ExportSaveResult(ExportSaveOutcome.Saved, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                return new ExportSaveResult(ExportSaveOutcome.Failed, target, ex.Message);
            }

            return new ExportSaveResult(ExportSaveOutcome.Failed, target, ex.Message);
        }
    }

    public static string Csv(IReadOnlyList<ExportRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var text = new StringBuilder();
        text.Append(string.Join(',', Header.Select(Cell))).Append("\r\n");
        foreach (ExportRow row in rows)
        {
            text.Append(string.Join(',', Fields(row).Select(Cell))).Append("\r\n");
        }

        return text.ToString();
    }

    public static string Html(IReadOnlyList<ExportRow> rows, DateTimeOffset exportedAt)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html>\r\n<html lang=\"en\">\r\n<head>\r\n<meta charset=\"utf-8\">\r\n<title>")
            .Append(Generator).Append(" – installed apps</title>\r\n<style>")
            .Append("body{font-family:Segoe UI,system-ui,sans-serif;margin:24px;color:#1f2937}")
            .Append("table{border-collapse:collapse;width:100%}th,td{text-align:left;padding:6px 10px;border-bottom:1px solid #e5e7eb}")
            .Append("th{background:#f3f4f6}td.n{text-align:right;font-variant-numeric:tabular-nums}")
            .Append("</style>\r\n</head>\r\n<body>\r\n<h1>Installed apps</h1>\r\n<p>")
            .Append(rows.Count.ToString(CultureInfo.InvariantCulture)).Append(" apps · ")
            .Append(WebUtility.HtmlEncode(exportedAt.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture)))
            .Append("</p>\r\n<table>\r\n<thead><tr>");
        foreach (string column in Header)
        {
            html.Append("<th>").Append(WebUtility.HtmlEncode(column)).Append("</th>");
        }

        html.Append("</tr></thead>\r\n<tbody>\r\n");
        foreach (ExportRow row in rows)
        {
            html.Append("<tr>");
            string[] fields = Fields(row);
            for (int i = 0; i < fields.Length; i++)
            {
                html.Append(i == 4 ? "<td class=\"n\">" : "<td>").Append(WebUtility.HtmlEncode(fields[i])).Append("</td>");
            }

            html.Append("</tr>\r\n");
        }

        html.Append("</tbody>\r\n</table>\r\n</body>\r\n</html>\r\n");
        return html.ToString();
    }

    private static string[] Fields(ExportRow row) =>
    [
        row.Name,
        row.Version ?? string.Empty,
        row.Publisher ?? string.Empty,
        row.InstallDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
        row.SizeBytes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
        row.Source,
    ];

    private static string Cell(string value)
    {
        string safe = value.Length > 0 && FormulaStarts.Contains(value[0]) && !IsNumber(value) ? "'" + value : value;
        return safe.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + safe.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : safe;
    }

    private static bool IsNumber(string value) => long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _);
}

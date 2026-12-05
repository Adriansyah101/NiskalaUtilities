using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Niskala.Core.Models;
using Niskala.Core.Safety;
using Niskala.Scanner.Inventory;

namespace Niskala.Scanner.Tests;

public sealed class AppExportTests : IDisposable
{
    private static readonly DateTimeOffset ExportedAt = new(2026, 12, 5, 10, 30, 0, TimeSpan.FromHours(7));

    private static readonly ExportRow[] Rows =
    [
        new("Photo Editor", "4.2.1", "Contoso, Ltd.", new DateOnly(2026, 11, 3), 524_288_000, "Win32"),
        new("Quote \"Tool\"", null, null, null, null, "MSI"),
        new("=HYPERLINK(\"x\")", "1", "<b>Evil</b>", null, 10, "Store"),
    ];

    private readonly DirectoryInfo _scratch = Directory.CreateTempSubdirectory("niskala-export-");

    public void Dispose() => _scratch.Delete(recursive: true);

    [Fact]
    public void Steam_apps_count_as_games()
    {
        InstalledApp steam = App("reg:hklm64:Steam App 570") with { InstallerKind = InstallerKind.Steam };
        InstalledApp byKey = App("reg:hklm64:Steam App 730");
        InstalledApp office = App("reg:hklm64:Office");

        Assert.True(AppCategories.IsGame(steam));
        Assert.Equal(SteamAppIdOf(byKey) is not null, AppCategories.IsGame(byKey));
        Assert.False(AppCategories.IsGame(office));
    }

    [Fact]
    public void Modify_needs_a_modify_command_on_an_unprotected_app()
    {
        Assert.True(AppCategories.CanModify(App("a") with { ModifyPath = "MsiExec.exe /I{00000000-0000-0000-0000-000000000001}" }));
        Assert.False(AppCategories.CanModify(App("b") with { ModifyPath = "  " }));
        Assert.False(AppCategories.CanModify(App("c") with { ModifyPath = "x.exe", IsProtected = true }));
    }

    [Theory]
    [InlineData(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Tool", @"Computer\HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Tool")]
    [InlineData(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Tool\", @"Computer\HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\Tool")]
    [InlineData(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\X", @"Computer\HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\X")]
    [InlineData(@"HKLM", @"Computer\HKEY_LOCAL_MACHINE")]
    [InlineData(@"XYZ\Software", null)]
    [InlineData(null, null)]
    public void Registry_keys_become_registry_editor_paths(string? key, string? expected) => Assert.Equal(expected, AppCategories.RegistryEditorPath(key));

    [Fact]
    public void Csv_quotes_fields_and_defuses_formulas()
    {
        string csv = InventoryExport.Csv(Rows);
        string[] lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal("Name,Version,Publisher,Install Date,Size (bytes),Source", lines[0]);
        Assert.Equal("Photo Editor,4.2.1,\"Contoso, Ltd.\",2026-11-03,524288000,Win32", lines[1]);
        Assert.Equal("\"Quote \"\"Tool\"\"\",,,,,MSI", lines[2]);
        Assert.StartsWith("\"'=HYPERLINK(", lines[3], StringComparison.Ordinal);
        Assert.Equal(4, lines.Length);
    }

    [Fact]
    public void Json_carries_every_row_with_camel_case_names()
    {
        using JsonDocument document = JsonDocument.Parse(InventoryExport.Render(Rows, ExportFormat.Json, ExportedAt));
        JsonElement apps = document.RootElement.GetProperty("apps");

        Assert.Equal(InventoryExport.Generator, document.RootElement.GetProperty("generator").GetString());
        Assert.Equal(3, apps.GetArrayLength());
        Assert.Equal("Photo Editor", apps[0].GetProperty("name").GetString());
        Assert.Equal(524_288_000, apps[0].GetProperty("sizeBytes").GetInt64());
        Assert.Equal("2026-11-03", apps[0].GetProperty("installDate").GetString());
        Assert.Equal(JsonValueKind.Null, apps[1].GetProperty("version").ValueKind);
    }

    [Fact]
    public void Html_escapes_text_and_lists_every_row()
    {
        string html = InventoryExport.Render(Rows, ExportFormat.Html, ExportedAt);

        Assert.StartsWith("<!DOCTYPE html>", html, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;Evil&lt;/b&gt;", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>Evil</b>", html, StringComparison.Ordinal);
        Assert.Equal(3, html.Split("<tr><td>", StringSplitOptions.None).Length - 1);
        Assert.Contains("3 apps", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("apps.csv", ExportFormat.Csv)]
    [InlineData("apps.JSON", ExportFormat.Json)]
    [InlineData("apps.htm", ExportFormat.Html)]
    [InlineData("apps.txt", null)]
    public void The_file_extension_picks_the_format(string path, ExportFormat? expected) => Assert.Equal(expected, InventoryExport.FormatFor(path));

    [Fact]
    public void Saving_writes_the_chosen_format_and_refuses_wrong_extensions()
    {
        PathGuard guard = PathGuard.ForCurrentMachine(NullLoggerFactory.Instance);
        string csv = Path.Combine(_scratch.FullName, "apps.csv");
        string html = Path.Combine(_scratch.FullName, "apps.html");

        ExportSaveResult saved = InventoryExport.Save(csv, Rows, ExportedAt, guard);
        ExportSaveResult page = InventoryExport.Save(html, Rows, ExportedAt, guard);
        ExportSaveResult wrong = InventoryExport.Save(Path.Combine(_scratch.FullName, "apps.exe"), Rows, ExportedAt, guard);

        Assert.True(saved.Saved);
        Assert.Equal(InventoryExport.Csv(Rows), File.ReadAllText(csv));
        Assert.True(page.Saved);
        Assert.Contains("Photo Editor", File.ReadAllText(html), StringComparison.Ordinal);
        Assert.Equal(ExportSaveOutcome.WrongExtension, wrong.Outcome);
        Assert.Equal(2, _scratch.GetFiles().Length);
    }

    [Fact]
    public void Saving_into_the_windows_folder_is_refused()
    {
        PathGuard guard = PathGuard.ForCurrentMachine(NullLoggerFactory.Instance);
        string target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "niskala-export-test.csv");

        ExportSaveResult result = InventoryExport.Save(target, Rows, ExportedAt, guard);

        Assert.Equal(ExportSaveOutcome.Refused, result.Outcome);
        Assert.False(File.Exists(target));
    }

    private static int? SteamAppIdOf(InstalledApp app) => Niskala.Scanner.Steam.SteamLibrary.AppId(app);

    private static InstalledApp App(string id) => new() { Id = id, Sources = AppSources.Registry, Scope = InstallScope.Machine, DisplayName = id };
}

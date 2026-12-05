using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace Niskala.UI.Services;

public sealed record UiSettings
{
    public bool LightTheme { get; init; }

    public bool SkipUpdateCheck { get; init; }

    public bool SkipInstallerWatch { get; init; }

    public string Language { get; init; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "id" ? IndonesianCode : EnglishCode;

    public string Page { get; init; } = nameof(Section.Apps);

    public string? SettingsTab { get; init; }

    public bool SkipSafeModeDrivers { get; init; }

    public bool SkipRestorePoints { get; init; }

    public bool HideRegistryApps { get; init; }

    public bool HideMsiApps { get; init; }

    public bool HideStoreApps { get; init; }

    public bool SkipFolderSizes { get; init; }

    public bool HideMicrosoftResources { get; init; }

    public bool HideWindowsResources { get; init; }

    public bool HideProtectedProcesses { get; init; }

    public bool ResumeOnExit { get; init; }

    [JsonIgnore]
    public bool Indonesian => Language == IndonesianCode;

    public const string EnglishCode = "en";
    public const string LegacyUpdatesPage = "Updates";
    public const string IndonesianCode = "id";

    private static readonly (Section Section, string Id)[] Pages =
    [
        (Section.Apps, nameof(Section.Apps)),
        (Section.Tracker, nameof(Section.Tracker)),
        (Section.Picker, nameof(Section.Picker)),
        (Section.QuickScan, nameof(Section.QuickScan)),
        (Section.SelectiveClean, nameof(Section.SelectiveClean)),
        (Section.Registry, nameof(Section.Registry)),
        (Section.Resources, nameof(Section.Resources)),
        (Section.Suspend, nameof(Section.Suspend)),
        (Section.Drives, nameof(Section.Drives)),
        (Section.Repair, nameof(Section.Repair)),
        (Section.DisplayDrivers, nameof(Section.DisplayDrivers)),
        (Section.History, nameof(Section.History)),
        (Section.Settings, nameof(Section.Settings)),
    ];

    public static IReadOnlyList<Section> KnownPages { get; } = [.. Pages.Select(p => p.Section)];

    public static Section StartPage(string? page, bool displayDrivers) => displayDrivers ? Section.DisplayDrivers : StartPage(page);

    public static Section StartPage(string? page)
    {
        if (string.Equals(page, LegacyUpdatesPage, StringComparison.Ordinal))
        {
            return Section.Settings;
        }

        foreach ((Section section, string id) in Pages)
        {
            if (string.Equals(id, page, StringComparison.Ordinal))
            {
                return section;
            }
        }

        return Section.Apps;
    }

    public static string PageId(Section section)
    {
        foreach ((Section known, string id) in Pages)
        {
            if (known == section)
            {
                return id;
            }
        }

        return nameof(Section.Apps);
    }

    public UiSettings Sanitized() => this with
    {
        Page = PageId(StartPage(Page)),
        Language = Language == IndonesianCode ? IndonesianCode : EnglishCode,
        SettingsTab = SettingsTabs.Id(SettingsTabs.Parse(SettingsTab)),
    };

    private static string File => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Niskala", "ui-settings.json");

    public static UiSettings Load()
    {
        try
        {
            using FileStream stream = System.IO.File.OpenRead(File);
            return Read(stream);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new UiSettings();
        }
    }

    public static UiSettings Read(Stream stream) => JsonSerializer.Deserialize(stream, UiSettingsContext.Default.UiSettings) ?? new UiSettings();

    internal void Save(ILogger logger)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File)!);
            using FileStream stream = System.IO.File.Create(File);
            JsonSerializer.Serialize(stream, this, UiSettingsContext.Default.UiSettings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            UiLog.SettingsSaveFailed(logger, ex);
        }
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(UiSettings))]
public sealed partial class UiSettingsContext : JsonSerializerContext;

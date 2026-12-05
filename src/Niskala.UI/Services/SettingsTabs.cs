namespace Niskala.UI.Services;

public enum SettingsTab
{
    General,
    Power,
    Integrations,
    Updates,
}

public static class SettingsTabs
{
    public static IReadOnlyList<SettingsTab> All { get; } = Enum.GetValues<SettingsTab>();

    public static SettingsTab Parse(string? id) => Enum.TryParse(id, ignoreCase: false, out SettingsTab tab) && Enum.IsDefined(tab) ? tab : SettingsTab.General;

    public static string Id(SettingsTab tab) => tab.ToString();

    public static int Index(SettingsTab tab) => (int)tab;

    public static SettingsTab At(int index) => index >= 0 && index < All.Count ? All[index] : SettingsTab.General;
}

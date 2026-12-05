namespace Niskala.Repair.Drivers;

public enum DriverOption
{
    RemoveMonitors,
    ResetDisplayScaling,
    CreateRestorePoint,
    RemoveVulkanRuntime,
    RememberLastGpu,
    SafeModePrompt,
    NvidiaInstallerFolder,
    NvidiaPhysX,
    Nvidia3DTvPlay,
    NvidiaApp,
    NvidiaBroadcast,
    NvidiaStorePanel,
    NvidiaShaderCache,
    KeepNvidiaProfiles,
    AmdInstallerFolder,
    AmdPciFilter,
    AmdAudioBus,
    AmdShaderCache,
    AmdStorePanel,
    IntelStorePanel,
    IntelGraphicsSoftware,
    IntelLevelZero,
    IntelEnduranceGaming,
    IntelNpu,
    IntelOemExtensions,
    QualcommStorePanel,
    QualcommNpu,
    QualcommOemExtensions,
}

public enum OptionTab
{
    General,
    Nvidia,
    Amd,
    Intel,
    Qualcomm,
}

public static class DriverOptionTable
{
    public static IReadOnlyList<DriverOption> All { get; } = Enum.GetValues<DriverOption>();

    public static OptionTab TabOf(DriverOption option) => option switch
    {
        <= DriverOption.SafeModePrompt => OptionTab.General,
        <= DriverOption.KeepNvidiaProfiles => OptionTab.Nvidia,
        <= DriverOption.AmdStorePanel => OptionTab.Amd,
        <= DriverOption.IntelOemExtensions => OptionTab.Intel,
        _ => OptionTab.Qualcomm,
    };

    public static IReadOnlyList<DriverOption> In(OptionTab tab) => [.. All.Where(o => TabOf(o) == tab)];

    public static bool IsExpert(DriverOption option) => option is DriverOption.IntelOemExtensions or DriverOption.QualcommOemExtensions;

    public static bool IsRisky(DriverOption option) => IsExpert(option) || option == DriverOption.AmdPciFilter;

    public static DriverOption? ParentOf(DriverOption option) => option == DriverOption.ResetDisplayScaling ? DriverOption.RemoveMonitors : null;

    public static bool Get(DriverCleanOptions options, DriverOption option)
    {
        ArgumentNullException.ThrowIfNull(options);
        return option switch
        {
            DriverOption.RemoveMonitors => options.RemoveMonitors,
            DriverOption.ResetDisplayScaling => options.ResetDisplayScaling,
            DriverOption.CreateRestorePoint => options.CreateRestorePoint,
            DriverOption.RemoveVulkanRuntime => options.RemoveVulkanRuntime,
            DriverOption.RememberLastGpu => options.RememberLastGpu,
            DriverOption.SafeModePrompt => options.SafeModePrompt,
            DriverOption.NvidiaInstallerFolder => options.NvidiaInstallerFolder,
            DriverOption.NvidiaPhysX => options.NvidiaPhysX,
            DriverOption.Nvidia3DTvPlay => options.Nvidia3DTvPlay,
            DriverOption.NvidiaApp => options.NvidiaApp,
            DriverOption.NvidiaBroadcast => options.NvidiaBroadcast,
            DriverOption.NvidiaStorePanel => options.NvidiaStorePanel,
            DriverOption.NvidiaShaderCache => options.NvidiaShaderCache,
            DriverOption.KeepNvidiaProfiles => options.KeepNvidiaProfiles,
            DriverOption.AmdInstallerFolder => options.AmdInstallerFolder,
            DriverOption.AmdPciFilter => options.AmdPciFilter,
            DriverOption.AmdAudioBus => options.AmdAudioBus,
            DriverOption.AmdShaderCache => options.AmdShaderCache,
            DriverOption.AmdStorePanel => options.AmdStorePanel,
            DriverOption.IntelStorePanel => options.IntelStorePanel,
            DriverOption.IntelGraphicsSoftware => options.IntelGraphicsSoftware,
            DriverOption.IntelLevelZero => options.IntelLevelZero,
            DriverOption.IntelEnduranceGaming => options.IntelEnduranceGaming,
            DriverOption.IntelNpu => options.IntelNpu,
            DriverOption.IntelOemExtensions => options.IntelOemExtensions,
            DriverOption.QualcommStorePanel => options.QualcommStorePanel,
            DriverOption.QualcommNpu => options.QualcommNpu,
            _ => options.QualcommOemExtensions,
        };
    }

    public static DriverCleanOptions With(DriverCleanOptions options, DriverOption option, bool value)
    {
        ArgumentNullException.ThrowIfNull(options);
        return option switch
        {
            DriverOption.RemoveMonitors => options with { RemoveMonitors = value, ResetDisplayScaling = value && options.ResetDisplayScaling },
            DriverOption.ResetDisplayScaling => options with { ResetDisplayScaling = value && options.RemoveMonitors },
            DriverOption.CreateRestorePoint => options with { CreateRestorePoint = value },
            DriverOption.RemoveVulkanRuntime => options with { RemoveVulkanRuntime = value },
            DriverOption.RememberLastGpu => options with { RememberLastGpu = value },
            DriverOption.SafeModePrompt => options with { SafeModePrompt = value },
            DriverOption.NvidiaInstallerFolder => options with { NvidiaInstallerFolder = value },
            DriverOption.NvidiaPhysX => options with { NvidiaPhysX = value },
            DriverOption.Nvidia3DTvPlay => options with { Nvidia3DTvPlay = value },
            DriverOption.NvidiaApp => options with { NvidiaApp = value },
            DriverOption.NvidiaBroadcast => options with { NvidiaBroadcast = value },
            DriverOption.NvidiaStorePanel => options with { NvidiaStorePanel = value },
            DriverOption.NvidiaShaderCache => options with { NvidiaShaderCache = value },
            DriverOption.KeepNvidiaProfiles => options with { KeepNvidiaProfiles = value },
            DriverOption.AmdInstallerFolder => options with { AmdInstallerFolder = value },
            DriverOption.AmdPciFilter => options with { AmdPciFilter = value },
            DriverOption.AmdAudioBus => options with { AmdAudioBus = value },
            DriverOption.AmdShaderCache => options with { AmdShaderCache = value },
            DriverOption.AmdStorePanel => options with { AmdStorePanel = value },
            DriverOption.IntelStorePanel => options with { IntelStorePanel = value },
            DriverOption.IntelGraphicsSoftware => options with { IntelGraphicsSoftware = value },
            DriverOption.IntelLevelZero => options with { IntelLevelZero = value },
            DriverOption.IntelEnduranceGaming => options with { IntelEnduranceGaming = value },
            DriverOption.IntelNpu => options with { IntelNpu = value },
            DriverOption.IntelOemExtensions => options with { IntelOemExtensions = value },
            DriverOption.QualcommStorePanel => options with { QualcommStorePanel = value },
            DriverOption.QualcommNpu => options with { QualcommNpu = value },
            _ => options with { QualcommOemExtensions = value },
        };
    }
}

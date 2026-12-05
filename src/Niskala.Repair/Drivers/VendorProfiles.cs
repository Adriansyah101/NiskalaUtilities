namespace Niskala.Repair.Drivers;

public enum PathRoot
{
    SystemDrive,
    ProgramFiles,
    ProgramFilesX86,
    ProgramData,
    LocalAppData,
    LocalLow,
}

public enum Component
{
    Driver,
    InstallerFolder,
    PhysX,
    ThreeDTvPlay,
    NvidiaApp,
    Broadcast,
    Profiles,
    GraphicsSoftware,
    LevelZero,
    EnduranceGaming,
}

public sealed record VendorFolder(PathRoot Root, string Path, Component Owner = Component.Driver);

public sealed record VendorKey(string Path, Component Owner = Component.Driver);

public sealed record VendorProgram(string NameStart, Component Owner = Component.Driver);

public sealed record CacheFolder(PathRoot Root, string Parent, IReadOnlyList<string> Names);

public sealed record VendorProfile(GpuVendor Vendor)
{
    public IReadOnlyList<VendorFolder> Folders { get; init; } = [];

    public IReadOnlyList<VendorKey> Keys { get; init; } = [];

    public IReadOnlyList<VendorProgram> Programs { get; init; } = [];

    public IReadOnlyList<string> StorePackages { get; init; } = [];

    public IReadOnlyList<string> Processes { get; init; } = [];

    public IReadOnlyList<string> Services { get; init; } = [];

    public IReadOnlyList<CacheFolder> Caches { get; init; } = [];
}

public static class VendorProfiles
{
    public static IReadOnlyList<CacheFolder> DirectXCaches { get; } = [new(PathRoot.LocalAppData, string.Empty, ["D3DSCache"])];

    public static IReadOnlyList<VendorProgram> VulkanRuntime { get; } = [new("Vulkan Run Time Libraries")];

    public static IReadOnlyList<VendorFolder> VulkanFolders { get; } =
    [
        new(PathRoot.ProgramFiles, "VulkanRT"),
        new(PathRoot.ProgramFilesX86, "VulkanRT"),
    ];

    public static VendorProfile Nvidia { get; } = new(GpuVendor.Nvidia)
    {
        Folders =
        [
            new(PathRoot.SystemDrive, "NVIDIA", Component.InstallerFolder),
            new(PathRoot.ProgramFiles, @"NVIDIA Corporation\NVIDIA App", Component.NvidiaApp),
            new(PathRoot.ProgramFiles, @"NVIDIA Corporation\NVIDIA GeForce Experience", Component.NvidiaApp),
            new(PathRoot.ProgramFiles, @"NVIDIA Corporation\NVIDIA Broadcast", Component.Broadcast),
            new(PathRoot.ProgramFiles, @"NVIDIA Corporation\Control Panel Client"),
            new(PathRoot.ProgramFiles, @"NVIDIA Corporation\Display.NvContainer"),
            new(PathRoot.ProgramFiles, @"NVIDIA Corporation\Installer2"),
            new(PathRoot.ProgramFiles, @"NVIDIA Corporation\NvContainer"),
            new(PathRoot.ProgramFiles, @"NVIDIA Corporation\NvBackend"),
            new(PathRoot.ProgramFiles, @"NVIDIA Corporation\FrameViewSDK"),
            new(PathRoot.ProgramFilesX86, @"NVIDIA Corporation\PhysX", Component.PhysX),
            new(PathRoot.ProgramFilesX86, @"NVIDIA Corporation\3D Vision", Component.ThreeDTvPlay),
            new(PathRoot.ProgramFilesX86, @"NVIDIA Corporation\Installer2"),
            new(PathRoot.ProgramData, @"NVIDIA Corporation\Drs", Component.Profiles),
            new(PathRoot.ProgramData, @"NVIDIA Corporation\NVIDIA App", Component.NvidiaApp),
            new(PathRoot.ProgramData, @"NVIDIA Corporation\GeForce Experience", Component.NvidiaApp),
            new(PathRoot.ProgramData, @"NVIDIA Corporation\Downloader"),
            new(PathRoot.ProgramData, @"NVIDIA Corporation\Installer2"),
            new(PathRoot.ProgramData, @"NVIDIA Corporation\NvContainer"),
            new(PathRoot.ProgramData, @"NVIDIA Corporation\Display.NvContainer"),
            new(PathRoot.ProgramData, "NVIDIA"),
            new(PathRoot.LocalAppData, @"NVIDIA Corporation\NVIDIA App", Component.NvidiaApp),
            new(PathRoot.LocalAppData, @"NVIDIA Corporation\GeForce Experience", Component.NvidiaApp),
            new(PathRoot.LocalAppData, @"NVIDIA Corporation\NVIDIA Broadcast", Component.Broadcast),
        ],
        Keys =
        [
            new(@"HKLM\SOFTWARE\NVIDIA Corporation\Global", Component.Profiles),
            new(@"HKLM\SOFTWARE\NVIDIA Corporation\Installer2"),
            new(@"HKLM\SOFTWARE\NVIDIA Corporation\NvContainer"),
            new(@"HKLM\SOFTWARE\NVIDIA Corporation\NVIDIA App", Component.NvidiaApp),
            new(@"HKLM\SOFTWARE\NVIDIA Corporation\Broadcast", Component.Broadcast),
            new(@"HKCU\Software\NVIDIA Corporation\Global", Component.Profiles),
            new(@"HKCU\Software\NVIDIA Corporation\NVIDIA App", Component.NvidiaApp),
        ],
        Programs =
        [
            new("NVIDIA Graphics Driver"),
            new("NVIDIA HD Audio Driver"),
            new("NVIDIA FrameView SDK"),
            new("NVIDIA PhysX", Component.PhysX),
            new("NVIDIA 3D Vision", Component.ThreeDTvPlay),
            new("NVIDIA GeForce Experience", Component.NvidiaApp),
            new("NVIDIA app", Component.NvidiaApp),
            new("NVIDIA Broadcast", Component.Broadcast),
        ],
        StorePackages = ["NVIDIACorp.NVIDIAControlPanel"],
        Processes = ["NVIDIA app", "NVIDIA Overlay", "NVIDIA Share", "NVIDIA Broadcast", "nvcplui", "nvcontainer", "nvsphelper64", "NVDisplay.Container"],
        Services = ["NvContainerLocalSystem", "NVDisplay.ContainerLocalSystem", "NvTelemetryContainer", "NvBroadcast.ContainerLocalSystem", "FvSvc"],
        Caches =
        [
            new(PathRoot.LocalAppData, "NVIDIA", ["DXCache", "GLCache", "OptixCache", "ComputeCache"]),
            new(PathRoot.LocalLow, "NVIDIA", ["PerDriverVersion"]),
            new(PathRoot.ProgramData, "NVIDIA Corporation", ["NV_Cache"]),
        ],
    };

    public static VendorProfile Amd { get; } = new(GpuVendor.Amd)
    {
        Folders =
        [
            new(PathRoot.SystemDrive, "AMD", Component.InstallerFolder),
            new(PathRoot.ProgramFiles, @"AMD\CNext"),
            new(PathRoot.ProgramFiles, @"AMD\CIM"),
            new(PathRoot.ProgramFiles, @"AMD\Performance Profile Client"),
            new(PathRoot.ProgramFiles, @"AMD\AMDSoftwareInstaller"),
            new(PathRoot.ProgramFiles, "ATI Technologies"),
            new(PathRoot.ProgramFilesX86, "ATI Technologies"),
            new(PathRoot.ProgramData, @"AMD\CN"),
            new(PathRoot.ProgramData, @"AMD\PPC"),
            new(PathRoot.LocalAppData, @"AMD\CN"),
            new(PathRoot.LocalAppData, "RadeonInstaller"),
        ],
        Keys =
        [
            new(@"HKLM\SOFTWARE\AMD\CN"),
            new(@"HKLM\SOFTWARE\ATI Technologies"),
            new(@"HKLM\SOFTWARE\WOW6432Node\ATI Technologies"),
            new(@"HKCU\Software\AMD\CN"),
            new(@"HKCU\Software\ATI"),
        ],
        Programs = [new("AMD Software"), new("AMD Radeon Software"), new("AMD Settings")],
        StorePackages = ["AdvancedMicroDevicesInc-2.AMDRadeonSoftware"],
        Processes = ["RadeonSoftware", "AMDRSServ", "AMDRSSrcExt", "amdow", "cncmd", "atieclxx"],
        Services = ["AMD External Events Utility"],
        Caches = [new(PathRoot.LocalAppData, "AMD", ["DxCache", "DxcCache", "Dx9Cache", "VkCache", "GLCache", "OglCache"])],
    };

    public static VendorProfile Intel { get; } = new(GpuVendor.Intel)
    {
        Folders =
        [
            new(PathRoot.ProgramFiles, @"Intel\Intel Graphics Software", Component.GraphicsSoftware),
            new(PathRoot.ProgramFiles, @"Intel\Intel Arc Control", Component.GraphicsSoftware),
            new(PathRoot.ProgramFiles, @"Intel\Intel Endurance Gaming", Component.EnduranceGaming),
            new(PathRoot.LocalAppData, @"Intel\Intel Graphics Software", Component.GraphicsSoftware),
            new(PathRoot.LocalAppData, @"Intel\ArcControl", Component.GraphicsSoftware),
        ],
        Programs =
        [
            new("Intel® Graphics Software", Component.GraphicsSoftware),
            new("Intel Graphics Software", Component.GraphicsSoftware),
            new("Intel® Arc Control", Component.GraphicsSoftware),
            new("Intel(R) Arc Control", Component.GraphicsSoftware),
            new("Intel® oneAPI Level Zero", Component.LevelZero),
            new("Intel(R) oneAPI Level Zero", Component.LevelZero),
            new("Intel® Endurance Gaming", Component.EnduranceGaming),
            new("Intel(R) Endurance Gaming", Component.EnduranceGaming),
        ],
        StorePackages = ["AppUp.IntelGraphicsExperience", "AppUp.IntelGraphicsControlPanel", "AppUp.IntelArcSoftware"],
        Processes = ["IntelGraphicsSoftware", "ArcControl", "ArcControlAssist", "ArcControlLauncher", "IGCC", "EnduranceGamingProcess"],
        Services = ["igccservice"],
        Caches = [new(PathRoot.LocalLow, "Intel", ["ShaderCache"])],
    };

    public static VendorProfile Qualcomm { get; } = new(GpuVendor.Qualcomm)
    {
        StorePackages = ["QualcommTechnologiesInc.SnapdragonControlPanel", "SnapdragonControlPanel"],
        Processes = ["SnapdragonControlPanel"],
        Caches = [new(PathRoot.LocalAppData, "QCOM", ["DXSCache"])],
    };

    public static VendorProfile For(GpuVendor vendor) => vendor switch
    {
        GpuVendor.Nvidia => Nvidia,
        GpuVendor.Amd => Amd,
        GpuVendor.Intel => Intel,
        _ => Qualcomm,
    };

    public static bool Keeps(GpuVendor vendor, Component component, DriverCleanOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return component switch
        {
            Component.InstallerFolder => vendor == GpuVendor.Amd ? !options.AmdInstallerFolder : !options.NvidiaInstallerFolder,
            Component.PhysX => !options.NvidiaPhysX,
            Component.ThreeDTvPlay => !options.Nvidia3DTvPlay,
            Component.NvidiaApp => !options.NvidiaApp,
            Component.Broadcast => !options.NvidiaBroadcast,
            Component.Profiles => options.KeepNvidiaProfiles,
            Component.GraphicsSoftware => !options.IntelGraphicsSoftware,
            Component.LevelZero => !options.IntelLevelZero,
            Component.EnduranceGaming => !options.IntelEnduranceGaming,
            _ => false,
        };
    }
}

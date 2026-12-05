using System.Runtime.InteropServices;
using System.Text;
using Niskala.Interop.Devices;

namespace Niskala.Repair.Drivers;

public sealed record DriverKeyValues(
    string? Description,
    string? Version,
    string? InfPath,
    string? InfSection,
    string? Provider,
    string? MatchingDeviceId,
    string? Bios);

public sealed record DisplayAdapter(int Number, string Name, GpuVendor Vendor, string DeviceId, string InstanceId)
{
    public string? Bios { get; init; }

    public string? DriverVersion { get; init; }

    public string? InfName { get; init; }

    public string? InfSection { get; init; }

    public string? Provider { get; init; }

    public bool HasDriver => !string.IsNullOrEmpty(InfName);
}

public enum WindowsArchitecture
{
    X64,
    Arm64,
    X86,
}

public sealed record SystemSummary(int Major, int Build, string? Release, WindowsArchitecture Architecture, BootMode BootMode)
{
    public const int Windows11FirstBuild = 22000;

    public string WindowsName => $"Windows {(Build >= Windows11FirstBuild ? 11 : Major)}";

    public string ArchitectureName => Architecture switch
    {
        WindowsArchitecture.Arm64 => "ARM64",
        WindowsArchitecture.X86 => "x86",
        _ => "x64",
    };

    public bool IsSafeMode => BootMode != BootMode.Normal;
}

public interface IDisplaySystem
{
    BootMode BootMode { get; }

    IReadOnlyList<DeviceRecord> Devices(Guid classGuid, bool presentOnly);

    DriverKeyValues? DriverValues(string driverKey);

    int RemoveDevice(Guid classGuid, string instanceId, out bool needsReboot);

    int UninstallDriverPackage(string infPath, out bool needsReboot);
}

public static class DisplayAdapterScanner
{
    public static IReadOnlyList<DisplayAdapter> Scan(IDisplaySystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        var adapters = new List<DisplayAdapter>();
        foreach (DeviceRecord device in system.Devices(DeviceSetupNative.DisplayClass, presentOnly: true))
        {
            DriverKeyValues? values = device.DriverKey is { Length: > 0 } key ? system.DriverValues(key) : null;
            string name = FirstText(device.Description, values?.Description) ?? device.InstanceId;
            GpuVendor vendor = GpuVendors.FromHardwareIds([.. device.HardwareIds, device.InstanceId]);
            string deviceId = FirstText(values?.MatchingDeviceId, device.HardwareIds.FirstOrDefault()) ?? device.InstanceId;
            adapters.Add(new DisplayAdapter(adapters.Count + 1, name, vendor, deviceId, device.InstanceId)
            {
                Bios = values?.Bios,
                DriverVersion = values?.Version,
                InfName = values?.InfPath,
                InfSection = values?.InfSection,
                Provider = values?.Provider,
            });
        }

        return adapters;
    }

    public static SystemSummary Summarize(IDisplaySystem system, int build, string? release)
    {
        ArgumentNullException.ThrowIfNull(system);
        WindowsArchitecture architecture = RuntimeInformation.OSArchitecture switch
        {
            Architecture.Arm64 => WindowsArchitecture.Arm64,
            Architecture.X86 => WindowsArchitecture.X86,
            _ => WindowsArchitecture.X64,
        };
        return new SystemSummary(Environment.OSVersion.Version.Major, build, release, architecture, system.BootMode);
    }

    public static string? DecodeBios(object? raw) => raw switch
    {
        string text => Clean(text),
        string[] lines => Clean(string.Join(' ', lines)),
        byte[] bytes => Clean(Encoding.Unicode.GetString(bytes, 0, bytes.Length & ~1)),
        _ => null,
    };

    private static string? Clean(string text)
    {
        string cleaned = text.Replace('\0', ' ').Trim();
        return cleaned.Length == 0 ? null : cleaned;
    }

    private static string? FirstText(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}

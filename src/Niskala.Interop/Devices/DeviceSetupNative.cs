using System.Runtime.InteropServices;

namespace Niskala.Interop.Devices;

public sealed record DeviceRecord(string InstanceId, string? Description, string? Manufacturer, IReadOnlyList<string> HardwareIds, string? DriverKey, bool IsPresent);

public enum BootMode
{
    Normal,
    SafeMinimal,
    SafeNetwork,
}

public static partial class DeviceSetupNative
{
    public const int ErrorSuccess = 0;
    public const int ErrorNotFound = 1168;

    public static readonly Guid DisplayClass = new("4d36e968-e325-11ce-bfc1-08002be10318");
    public static readonly Guid MonitorClass = new("4d36e96e-e325-11ce-bfc1-08002be10318");

    private const uint DigcfPresent = 0x2;
    private const uint SpdrpDeviceDesc = 0x0;
    private const uint SpdrpHardwareId = 0x1;
    private const uint SpdrpDriver = 0x9;
    private const uint SpdrpManufacturer = 0xB;
    private const int ErrorInsufficientBuffer = 122;
    private const uint ConfigSuccess = 0;
    private const uint ForceDeleteInf = 0x1;
    private const int SmCleanBoot = 67;
    private const int SafeBootMinimal = 1;
    private const int SafeBootNetwork = 2;
    private const int InstanceIdChars = 512;
    private const int DeviceInfoDataSize = 32;
    private static readonly nint InvalidHandle = -1;

    public static BootMode CurrentBootMode() => GetSystemMetrics(SmCleanBoot) switch
    {
        SafeBootMinimal => BootMode.SafeMinimal,
        SafeBootNetwork => BootMode.SafeNetwork,
        _ => BootMode.Normal,
    };

    public static unsafe IReadOnlyList<DeviceRecord> List(Guid classGuid, bool presentOnly)
    {
        nint set = SetupDiGetClassDevsW(&classGuid, null, 0, presentOnly ? DigcfPresent : 0);
        if (set == InvalidHandle)
        {
            return [];
        }

        try
        {
            var devices = new List<DeviceRecord>();
            var data = new DeviceInfoData { Size = DeviceInfoDataSize };
            for (uint index = 0; SetupDiEnumDeviceInfo(set, index, &data); index++)
            {
                if (InstanceId(set, &data) is not { } id)
                {
                    continue;
                }

                bool present = CM_Get_DevNode_Status(out _, out _, data.DevInst, 0) == ConfigSuccess;
                devices.Add(new DeviceRecord(
                    id,
                    Text(set, &data, SpdrpDeviceDesc),
                    Text(set, &data, SpdrpManufacturer),
                    MultiText(set, &data, SpdrpHardwareId),
                    Text(set, &data, SpdrpDriver),
                    present));
            }

            return devices;
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
    }

    public static unsafe int TryRemoveDevice(Guid classGuid, string instanceId, out bool needsReboot)
    {
        ArgumentException.ThrowIfNullOrEmpty(instanceId);
        needsReboot = false;
        nint set = SetupDiGetClassDevsW(&classGuid, null, 0, 0);
        if (set == InvalidHandle)
        {
            return Marshal.GetLastPInvokeError();
        }

        try
        {
            var data = new DeviceInfoData { Size = DeviceInfoDataSize };
            for (uint index = 0; SetupDiEnumDeviceInfo(set, index, &data); index++)
            {
                if (!string.Equals(InstanceId(set, &data), instanceId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!DiUninstallDevice(0, set, &data, 0, out int reboot))
                {
                    return Marshal.GetLastPInvokeError();
                }

                needsReboot = reboot != 0;
                return ErrorSuccess;
            }

            return ErrorNotFound;
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
    }

    public static int TryUninstallDriverPackage(string infPath, out bool needsReboot)
    {
        ArgumentException.ThrowIfNullOrEmpty(infPath);
        if (DiUninstallDriverW(0, infPath, 0, out int reboot))
        {
            needsReboot = reboot != 0;
            return ErrorSuccess;
        }

        needsReboot = false;
        return SetupUninstallOEMInfW(Path.GetFileName(infPath), ForceDeleteInf, 0) ? ErrorSuccess : Marshal.GetLastPInvokeError();
    }

    private static unsafe string? InstanceId(nint set, DeviceInfoData* data)
    {
        char* buffer = stackalloc char[InstanceIdChars];
        return SetupDiGetDeviceInstanceIdW(set, data, buffer, InstanceIdChars, out _) ? new string(buffer) : null;
    }

    private static unsafe string? Text(nint set, DeviceInfoData* data, uint property) =>
        Property(set, data, property) is { } bytes ? Decode(bytes).FirstOrDefault() : null;

    private static unsafe string[] MultiText(nint set, DeviceInfoData* data, uint property) =>
        Property(set, data, property) is { } bytes ? Decode(bytes) : [];

    private static unsafe byte[]? Property(nint set, DeviceInfoData* data, uint property)
    {
        if (SetupDiGetDeviceRegistryPropertyW(set, data, property, out _, null, 0, out uint required)
            || Marshal.GetLastPInvokeError() != ErrorInsufficientBuffer || required == 0)
        {
            return null;
        }

        byte[] buffer = new byte[required];
        fixed (byte* pointer = buffer)
        {
            return SetupDiGetDeviceRegistryPropertyW(set, data, property, out _, pointer, required, out _) ? buffer : null;
        }
    }

    private static string[] Decode(byte[] bytes) =>
        MemoryMarshal.Cast<byte, char>(bytes.AsSpan(0, bytes.Length & ~1)).ToString()
            .Split('\0', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    private static unsafe partial nint SetupDiGetClassDevsW(Guid* classGuid, char* enumerator, nint parent, uint flags);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool SetupDiEnumDeviceInfo(nint set, uint index, DeviceInfoData* data);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool SetupDiGetDeviceInstanceIdW(nint set, DeviceInfoData* data, char* buffer, int size, out int required);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool SetupDiGetDeviceRegistryPropertyW(nint set, DeviceInfoData* data, uint property, out uint type, byte* buffer, uint size, out uint required);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetupDiDestroyDeviceInfoList(nint set);

    [LibraryImport("setupapi.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetupUninstallOEMInfW(string infFileName, uint flags, nint reserved);

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Get_DevNode_Status(out uint status, out uint problem, uint node, uint flags);

    [LibraryImport("newdev.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool DiUninstallDevice(nint parent, nint set, DeviceInfoData* data, uint flags, out int needReboot);

    [LibraryImport("newdev.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DiUninstallDriverW(nint parent, string infPath, uint flags, out int needReboot);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    [StructLayout(LayoutKind.Explicit, Size = DeviceInfoDataSize)]
    private struct DeviceInfoData
    {
        [FieldOffset(0)]
        public int Size;

        [FieldOffset(4)]
        public Guid ClassGuid;

        [FieldOffset(20)]
        public uint DevInst;

        [FieldOffset(24)]
        public nuint Reserved;
    }
}

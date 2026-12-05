using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Niskala.Interop.Power;

public readonly record struct BatteryReading(uint PowerState, uint Capacity, uint FullChargedCapacity, uint DesignedCapacity, int Rate, bool RelativeCapacity);

public static partial class BatteryNative
{
    public const uint PowerOnLine = 0x1;
    public const uint PowerDischarging = 0x2;
    public const uint PowerCharging = 0x4;
    public const uint PowerCritical = 0x8;
    public const uint UnknownCapacity = 0xFFFFFFFF;

    private const uint IoctlQueryTag = 0x00294040;
    private const uint IoctlQueryInformation = 0x00294044;
    private const uint IoctlQueryStatus = 0x0029404C;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint ShareReadWrite = 0x3;
    private const uint OpenExisting = 3;
    private const uint ConfigSuccess = 0;
    private const uint InterfaceListPresent = 0;
    private const uint SystemBatteryFlag = 0x80000000;
    private const uint RelativeCapacityFlag = 0x40000000;
    private const int BatteryInformationLevel = 0;
    private const int ErrorFileNotFound = 2;
    private const int ErrorInvalidData = 13;
    private const int ErrorNotSystemBattery = 50;

    private static readonly Guid BatteryInterface = new(0x72631e54, 0x78a4, 0x11d0, 0xbc, 0xf7, 0x00, 0xaa, 0x00, 0xb7, 0xb3, 0x2a);

    public static IReadOnlyList<BatteryReading> ReadAll()
    {
        var readings = new List<BatteryReading>();
        foreach (string path in DevicePaths())
        {
            if (TryRead(path, out BatteryReading reading) == 0)
            {
                readings.Add(reading);
            }
        }

        return readings;
    }

    public static unsafe IReadOnlyList<string> DevicePaths()
    {
        Guid batteryInterface = BatteryInterface;
        if (CM_Get_Device_Interface_List_Size(out uint length, &batteryInterface, null, InterfaceListPresent) != ConfigSuccess || length <= 1)
        {
            return [];
        }

        char[] buffer = new char[length];
        fixed (char* chars = buffer)
        {
            if (CM_Get_Device_Interface_List(&batteryInterface, null, chars, length, InterfaceListPresent) != ConfigSuccess)
            {
                return [];
            }
        }

        return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    public static unsafe int TryRead(string path, out BatteryReading reading)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        reading = default;
        using SafeFileHandle battery = CreateFile(path, GenericRead | GenericWrite, ShareReadWrite, 0, OpenExisting, 0, 0);
        if (battery.IsInvalid)
        {
            return Marshal.GetLastPInvokeError();
        }

        uint wait = 0;
        uint tag = 0;
        if (!DeviceIoControl(battery, IoctlQueryTag, &wait, sizeof(uint), &tag, sizeof(uint), out uint returned, 0))
        {
            return Marshal.GetLastPInvokeError();
        }

        if (returned < sizeof(uint) || tag == 0)
        {
            return ErrorFileNotFound;
        }

        var query = new InformationQuery { Tag = tag, Level = BatteryInformationLevel };
        var information = default(Information);
        if (!DeviceIoControl(battery, IoctlQueryInformation, &query, (uint)sizeof(InformationQuery), &information, (uint)sizeof(Information), out returned, 0))
        {
            return Marshal.GetLastPInvokeError();
        }

        if (returned < sizeof(Information))
        {
            return ErrorInvalidData;
        }

        if ((information.Capabilities & SystemBatteryFlag) == 0)
        {
            return ErrorNotSystemBattery;
        }

        var request = new StatusQuery { Tag = tag };
        var status = default(Status);
        if (!DeviceIoControl(battery, IoctlQueryStatus, &request, (uint)sizeof(StatusQuery), &status, (uint)sizeof(Status), out returned, 0))
        {
            return Marshal.GetLastPInvokeError();
        }

        if (returned < sizeof(Status))
        {
            return ErrorInvalidData;
        }

        reading = new BatteryReading(
            status.PowerState,
            status.Capacity,
            information.FullChargedCapacity,
            information.DesignedCapacity,
            status.Rate,
            (information.Capabilities & RelativeCapacityFlag) != 0);
        return 0;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool DeviceIoControl(SafeFileHandle device, uint code, void* input, uint inputSize, void* output, uint outputSize, out uint returned, nint overlapped);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_List_SizeW")]
    private static unsafe partial uint CM_Get_Device_Interface_List_Size(out uint length, Guid* interfaceClass, char* deviceId, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_ListW")]
    private static unsafe partial uint CM_Get_Device_Interface_List(Guid* interfaceClass, char* deviceId, char* buffer, uint length, uint flags);

    [StructLayout(LayoutKind.Explicit, Size = 12)]
    private struct InformationQuery
    {
        [FieldOffset(0)]
        public uint Tag;

        [FieldOffset(4)]
        public int Level;

        [FieldOffset(8)]
        public int AtRate;
    }

    [StructLayout(LayoutKind.Explicit, Size = 36)]
    private struct Information
    {
        [FieldOffset(0)]
        public uint Capabilities;

        [FieldOffset(12)]
        public uint DesignedCapacity;

        [FieldOffset(16)]
        public uint FullChargedCapacity;
    }

    [StructLayout(LayoutKind.Explicit, Size = 20)]
    private struct StatusQuery
    {
        [FieldOffset(0)]
        public uint Tag;

        [FieldOffset(4)]
        public uint Timeout;

        [FieldOffset(8)]
        public uint PowerState;

        [FieldOffset(12)]
        public uint LowCapacity;

        [FieldOffset(16)]
        public uint HighCapacity;
    }

    [StructLayout(LayoutKind.Explicit, Size = 16)]
    private struct Status
    {
        [FieldOffset(0)]
        public uint PowerState;

        [FieldOffset(4)]
        public uint Capacity;

        [FieldOffset(8)]
        public uint Voltage;

        [FieldOffset(12)]
        public int Rate;
    }
}

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Niskala.Interop.Power;

public static partial class ChargeControlNative
{
    public const uint ModeQuery = 0xFF;

    private const string EnergyDevice = @"\\.\EnergyDrv";
    private const uint IoctlChargeMode = 0x831020F8;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint ShareReadWrite = 0x3;
    private const uint OpenExisting = 3;

    public static unsafe int TryExchange(uint input, out uint output, out uint returned)
    {
        output = 0;
        returned = 0;
        using SafeFileHandle device = CreateFile(EnergyDevice, GenericRead | GenericWrite, ShareReadWrite, 0, OpenExisting, 0, 0);
        if (device.IsInvalid)
        {
            return Marshal.GetLastPInvokeError();
        }

        uint value = input;
        uint result = 0;
        if (!DeviceIoControl(device, IoctlChargeMode, &value, sizeof(uint), &result, sizeof(uint), out returned, 0))
        {
            return Marshal.GetLastPInvokeError();
        }

        output = result;
        return 0;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool DeviceIoControl(SafeFileHandle device, uint code, void* input, uint inputSize, void* output, uint outputSize, out uint returned, nint overlapped);
}

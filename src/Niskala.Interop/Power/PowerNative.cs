using System.Runtime.InteropServices;

namespace Niskala.Interop.Power;

public static partial class PowerNative
{
    public const byte AcOffline = 0;
    public const byte AcOnline = 1;
    public const byte AcUnknown = 255;

    public static bool IsOnBattery() => GetSystemPowerStatus(out SystemPowerStatus status) && OnBattery(status.AcLineStatus);

    public static bool OnBattery(byte acLineStatus) => acLineStatus == AcOffline;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemPowerStatus(out SystemPowerStatus status);

    [StructLayout(LayoutKind.Explicit, Size = 12)]
    private struct SystemPowerStatus
    {
        [FieldOffset(0)]
        public byte AcLineStatus;
    }
}

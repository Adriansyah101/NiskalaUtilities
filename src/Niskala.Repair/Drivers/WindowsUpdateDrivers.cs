using System.Buffers.Binary;
using Microsoft.Win32;
using Niskala.Guardian.Settings;
using Niskala.Interop.Registry;

namespace Niskala.Repair.Drivers;

public sealed record DriverUpdatePolicy(int? ExcludeDrivers, int? SearchOrder)
{
    public bool IsPrevented => ExcludeDrivers == WindowsUpdateDrivers.Excluded || SearchOrder == WindowsUpdateDrivers.SearchDisabled;
}

public static class WindowsUpdateDrivers
{
    public const string PolicyKey = @"HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
    public const string ExcludeValue = "ExcludeWUDriversInQualityUpdate";
    public const string SearchKey = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching";
    public const string SearchOrderValue = "SearchOrderConfig";
    public const string SubjectId = "display-driver.windows-update";
    public const int Excluded = 1;
    public const int SearchDisabled = 0;
    public const int SearchDefault = 1;

    private const int DwordKind = (int)RegistryValueKind.DWord;

    public static IReadOnlyList<SettingChange> Prevent() =>
    [
        SettingChange.Value(PolicyKey, ExcludeValue, Dword(ExcludeValue, Excluded)),
        SettingChange.Value(SearchKey, SearchOrderValue, Dword(SearchOrderValue, SearchDisabled)),
    ];

    public static IReadOnlyList<SettingChange> Defaults() =>
    [
        SettingChange.Value(PolicyKey, ExcludeValue, null),
        SettingChange.Value(SearchKey, SearchOrderValue, Dword(SearchOrderValue, SearchDefault)),
    ];

    public static DriverUpdatePolicy Read() => new(
        ReadDword(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", ExcludeValue),
        ReadDword(@"SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", SearchOrderValue));

    public static RawRegistryValue Dword(string name, int value)
    {
        byte[] data = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(data, value);
        return new RawRegistryValue(name, DwordKind, data);
    }

    private static int? ReadDword(string key, string name)
    {
        using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey? opened = machine.OpenSubKey(key);
        return opened?.GetValue(name) is int value ? value : null;
    }
}

using System.Runtime.InteropServices;
using Niskala.Interop.Power;
using Niskala.Interop.Wmi;

namespace Niskala.Optimizer.Battery;

public sealed class SystemConservationDevice : IConservationDevice
{
    public static SystemConservationDevice Instance { get; } = new();

    public int TryExchange(uint input, out uint output, out uint returned) => ChargeControlNative.TryExchange(input, out output, out returned);
}

public sealed class SystemThresholdDevice : IThresholdDevice
{
    public const string Namespace = @"root\WMI";
    public const string ClassName = "AsusAtkWmi_WMNB";

    private const string InstanceKey = "InstanceName";
    private const string StatusMethod = "DSTS";
    private const string SetMethod = "DEVS";
    private const string DeviceArgument = "Device_ID";
    private const string ControlArgument = "Control_status";
    private const string StatusOutput = "device_status";
    private const string SetOutput = "result";
    private const int ErrorNotFound = 2;
    private const int ErrorInvalidData = 13;

    private readonly Lazy<string?> _path = new(FindInstance);

    public static SystemThresholdDevice Instance { get; } = new();

    public int TryStatus(int deviceId, out int status)
    {
        status = 0;
        int error = Invoke(StatusMethod, [new(DeviceArgument, deviceId)], StatusOutput, out int? value);
        if (error != 0)
        {
            return error;
        }

        status = value ?? 0;
        return value is null ? ErrorInvalidData : 0;
    }

    public int TrySet(int deviceId, int value, out int result)
    {
        result = 0;
        int error = Invoke(SetMethod, [new(DeviceArgument, deviceId), new(ControlArgument, value)], SetOutput, out int? answer);
        result = answer ?? 0;
        return error;
    }

    private int Invoke(string method, KeyValuePair<string, object>[] inputs, string output, out int? value)
    {
        value = null;
        if (_path.Value is not { } path)
        {
            return ErrorNotFound;
        }

        try
        {
            int error = WmiNative.TryInvokeOn(Namespace, ClassName, path, method, inputs, [output], out Dictionary<string, object?> outputs);
            if (error == 0 && outputs.TryGetValue(output, out object? answer) && answer is int number)
            {
                value = number;
            }

            return error;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or IOException or ArgumentException)
        {
            return ex.HResult;
        }
    }

    private static string? FindInstance()
    {
        try
        {
            return WmiNative.TryQuery(Namespace, $"SELECT {InstanceKey} FROM {ClassName}", [InstanceKey], out List<Dictionary<string, object?>> rows) == 0
                && rows.Select(r => r.GetValueOrDefault(InstanceKey) as string).FirstOrDefault(n => !string.IsNullOrEmpty(n)) is { } name
                ? WmiNative.InstancePath(ClassName, InstanceKey, name)
                : null;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or IOException or ArgumentException)
        {
            return null;
        }
    }
}

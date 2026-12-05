using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Niskala.Interop.Power;

namespace Niskala.Optimizer.Battery;

public sealed record ChargeSnapshot(BatteryStatus Battery, ChargeCapability Capability)
{
    public static ChargeSnapshot NoBattery { get; } = new(BatteryStatus.None, ChargeCapability.Unsupported);
}

public sealed class ChargeLimitService
{
    private readonly Func<IReadOnlyList<BatteryReading>> _readBatteries;
    private readonly IReadOnlyList<IChargeController> _controllers;
    private readonly ChargeLimitStore _store;
    private readonly ILogger _logger;
    private readonly Lock _gate = new();

    public ChargeLimitService(Func<IReadOnlyList<BatteryReading>> readBatteries, IReadOnlyList<IChargeController> controllers, ChargeLimitStore store, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(readBatteries);
        ArgumentNullException.ThrowIfNull(controllers);
        ArgumentNullException.ThrowIfNull(store);
        _readBatteries = readBatteries;
        _controllers = controllers;
        _store = store;
        _logger = logger ?? NullLogger.Instance;
    }

    public ChargeLimitPreference Preference => _store.Load();

    public BatteryStatus ReadBattery() => BatteryStatus.From(_readBatteries());

    public ChargeSnapshot Probe()
    {
        lock (_gate)
        {
            BatteryStatus battery = ReadBattery();
            return battery.Present ? new ChargeSnapshot(battery, Detect().Capability) : ChargeSnapshot.NoBattery;
        }
    }

    public ChargeApplyResult Apply(ChargeLimitPreference preference)
    {
        ArgumentNullException.ThrowIfNull(preference);
        ChargeLimitPreference normalized = preference.Normalized();
        _store.Save(normalized);
        return Send(normalized);
    }

    public void Remember(ChargeLimitPreference preference)
    {
        ArgumentNullException.ThrowIfNull(preference);
        _store.Save(preference.Normalized());
    }

    public ChargeApplyResult? ReapplySaved()
    {
        ChargeLimitPreference saved = _store.Load();
        return saved.Enabled ? Send(saved) : null;
    }

    private ChargeApplyResult Send(ChargeLimitPreference preference)
    {
        lock (_gate)
        {
            if (!ReadBattery().Present)
            {
                return new ChargeApplyResult(ChargeApplyOutcome.NoBattery);
            }

            (IChargeController? controller, ChargeCapability capability) = Detect();
            ChargeApplyResult result = controller?.Apply(preference.Enabled, preference.Limit) ?? new ChargeApplyResult(ChargeApplyOutcome.Unsupported);
            OptimizerLog.ChargeLimitApplied(_logger, capability.Kind, preference.Enabled, preference.Limit, result.Outcome, result.Error);
            return result;
        }
    }

    private (IChargeController? Controller, ChargeCapability Capability) Detect()
    {
        foreach (IChargeController controller in _controllers)
        {
            ChargeCapability capability = controller.Probe();
            if (capability.CanControl)
            {
                return (controller, capability);
            }
        }

        return (null, ChargeCapability.Unsupported);
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(ChargeLimitPreference))]
internal sealed partial class ChargeLimitJsonContext : JsonSerializerContext;

public sealed class ChargeLimitStore(string path, ILogger? logger = null)
{
    public const string FileName = "charge-limit.json";

    private readonly ILogger _logger = logger ?? NullLogger.Instance;

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Niskala", FileName);

    public ChargeLimitPreference Load()
    {
        try
        {
            if (!File.Exists(path))
            {
                return new ChargeLimitPreference();
            }

            using FileStream stream = File.OpenRead(path);
            return (JsonSerializer.Deserialize(stream, ChargeLimitJsonContext.Default.ChargeLimitPreference) ?? new ChargeLimitPreference()).Normalized();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            OptimizerLog.ChargeLimitStoreFailed(_logger, path, ex.Message);
            return new ChargeLimitPreference();
        }
    }

    public void Save(ChargeLimitPreference preference)
    {
        ArgumentNullException.ThrowIfNull(preference);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using FileStream stream = File.Create(path);
            JsonSerializer.Serialize(stream, preference.Normalized(), ChargeLimitJsonContext.Default.ChargeLimitPreference);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            OptimizerLog.ChargeLimitStoreFailed(_logger, path, ex.Message);
        }
    }
}

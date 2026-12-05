using Niskala.Interop.Power;

namespace Niskala.Optimizer.Battery;

public static class ChargeLimit
{
    public const int Minimum = 50;
    public const int Maximum = 80;
    public const int Step = 5;
    public const int ResumeGap = 5;
    public const int Default = 80;

    public static IReadOnlyList<int> Presets { get; } = [50, 55, 60, 65, 70, 75, 80];

    public static int Snap(double value)
    {
        if (double.IsNaN(value))
        {
            return Default;
        }

        double clamped = Math.Clamp(value, Minimum, Maximum);
        return (int)(Math.Round((clamped - Minimum) / Step, MidpointRounding.AwayFromZero) * Step) + Minimum;
    }

    public static int ResumeBelow(int limit) => Snap(limit) - ResumeGap;
}

public enum ChargeState
{
    NoBattery,
    OnBattery,
    Charging,
    Holding,
    Full,
}

public sealed record BatteryStatus(int Count, int? Percent, ChargeState State)
{
    public const int FullAt = 99;

    public static BatteryStatus None { get; } = new(0, null, ChargeState.NoBattery);

    public bool Present => Count > 0;

    public bool OnAc => State is ChargeState.Charging or ChargeState.Holding or ChargeState.Full;

    public static BatteryStatus From(IReadOnlyList<BatteryReading> readings)
    {
        ArgumentNullException.ThrowIfNull(readings);
        if (readings.Count == 0)
        {
            return None;
        }

        int? percent = PercentOf(readings);
        bool online = readings.Any(r => (r.PowerState & BatteryNative.PowerOnLine) != 0);
        bool charging = readings.Any(r => (r.PowerState & BatteryNative.PowerCharging) != 0);
        ChargeState state = !online ? ChargeState.OnBattery
            : charging ? ChargeState.Charging
            : percent >= FullAt ? ChargeState.Full
            : ChargeState.Holding;
        return new BatteryStatus(readings.Count, percent, state);
    }

    private static int? PercentOf(IReadOnlyList<BatteryReading> readings)
    {
        long capacity = 0;
        long full = 0;
        var relative = new List<double>();
        foreach (BatteryReading reading in readings.Where(r => r.Capacity != BatteryNative.UnknownCapacity))
        {
            if (reading.RelativeCapacity)
            {
                relative.Add(Math.Min(reading.Capacity, 100));
            }
            else if (reading.FullChargedCapacity > 0)
            {
                capacity += Math.Min(reading.Capacity, reading.FullChargedCapacity);
                full += reading.FullChargedCapacity;
            }
        }

        if (full > 0)
        {
            relative.Add(100.0 * capacity / full);
        }

        return relative.Count == 0 ? null : (int)Math.Round(relative.Average(), MidpointRounding.AwayFromZero);
    }
}

public sealed record ChargeLimitPreference
{
    public bool Enabled { get; init; }

    public int Limit { get; init; } = ChargeLimit.Default;

    public ChargeLimitPreference Normalized() => Limit == ChargeLimit.Snap(Limit) ? this : this with { Limit = ChargeLimit.Snap(Limit) };
}

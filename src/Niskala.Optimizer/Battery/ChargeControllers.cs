namespace Niskala.Optimizer.Battery;

public enum ChargeControlKind
{
    None,
    CustomLimit,
    FixedConservation,
}

public sealed record ChargeCapability(ChargeControlKind Kind, bool? IsActive)
{
    public static ChargeCapability Unsupported { get; } = new(ChargeControlKind.None, null);

    public bool CanControl => Kind != ChargeControlKind.None;
}

public enum ChargeApplyOutcome
{
    Applied,
    AlreadySet,
    Unsupported,
    NoBattery,
    Failed,
    NotConfirmed,
}

public sealed record ChargeApplyResult(ChargeApplyOutcome Outcome, int Error = 0)
{
    public bool Succeeded => Outcome is ChargeApplyOutcome.Applied or ChargeApplyOutcome.AlreadySet;
}

public interface IChargeController
{
    ChargeCapability Probe();

    ChargeApplyResult Apply(bool enabled, int limit);
}

public interface IConservationDevice
{
    int TryExchange(uint input, out uint output, out uint returned);
}

public interface IThresholdDevice
{
    int TryStatus(int deviceId, out int status);

    int TrySet(int deviceId, int value, out int result);
}

public sealed class ConservationController(IConservationDevice device, Action<TimeSpan>? pause = null) : IChargeController
{
    public const uint ModeQuery = 0xFF;
    public const uint ConservationOn = 0x03;
    public const uint ConservationOff = 0x05;
    public const uint RapidChargeOff = 0x08;
    public const int ConservationBit = 5;
    public const int RapidChargeBit = 2;
    public const int ConfirmAttempts = 3;

    public static readonly TimeSpan ConfirmDelay = TimeSpan.FromMilliseconds(200);

    private readonly Action<TimeSpan> _pause = pause ?? Thread.Sleep;

    public static bool IsSet(uint mode, int bit) => (mode & (1u << bit)) != 0;

    public ChargeCapability Probe() =>
        TryReadMode(out uint mode) ? new ChargeCapability(ChargeControlKind.FixedConservation, IsSet(mode, ConservationBit)) : ChargeCapability.Unsupported;

    public ChargeApplyResult Apply(bool enabled, int limit)
    {
        if (!TryReadMode(out uint mode))
        {
            return new ChargeApplyResult(ChargeApplyOutcome.Unsupported);
        }

        if (IsSet(mode, ConservationBit) == enabled)
        {
            return new ChargeApplyResult(ChargeApplyOutcome.AlreadySet);
        }

        if (enabled && IsSet(mode, RapidChargeBit))
        {
            int rapid = device.TryExchange(RapidChargeOff, out _, out _);
            if (rapid != 0)
            {
                return new ChargeApplyResult(ChargeApplyOutcome.Failed, rapid);
            }
        }

        int error = device.TryExchange(enabled ? ConservationOn : ConservationOff, out _, out _);
        if (error != 0)
        {
            return new ChargeApplyResult(ChargeApplyOutcome.Failed, error);
        }

        for (int attempt = 0; attempt < ConfirmAttempts; attempt++)
        {
            if (attempt > 0)
            {
                _pause(ConfirmDelay);
            }

            if (TryReadMode(out uint after) && IsSet(after, ConservationBit) == enabled)
            {
                return new ChargeApplyResult(ChargeApplyOutcome.Applied);
            }
        }

        return new ChargeApplyResult(ChargeApplyOutcome.NotConfirmed);
    }

    private bool TryReadMode(out uint mode) =>
        device.TryExchange(ModeQuery, out mode, out uint returned) == 0 && returned >= sizeof(uint);
}

public sealed class ThresholdController(IThresholdDevice device) : IChargeController
{
    public const int LimitDevice = 0x00120057;
    public const int PresenceBit = 0x00010000;
    public const int Unlimited = 100;
    public const int Confirmed = 1;

    private static readonly int[] UnsupportedAnswers = [unchecked((int)0xFFFFFFFE), -1];

    public ChargeCapability Probe() =>
        IsPresent() ? new ChargeCapability(ChargeControlKind.CustomLimit, null) : ChargeCapability.Unsupported;

    public ChargeApplyResult Apply(bool enabled, int limit)
    {
        if (!IsPresent())
        {
            return new ChargeApplyResult(ChargeApplyOutcome.Unsupported);
        }

        int error = device.TrySet(LimitDevice, enabled ? ChargeLimit.Snap(limit) : Unlimited, out int result);
        if (error != 0)
        {
            return new ChargeApplyResult(ChargeApplyOutcome.Failed, error);
        }

        return new ChargeApplyResult(result == Confirmed ? ChargeApplyOutcome.Applied : ChargeApplyOutcome.NotConfirmed);
    }

    private bool IsPresent() =>
        device.TryStatus(LimitDevice, out int status) == 0 && !UnsupportedAnswers.Contains(status) && (status & PresenceBit) != 0;
}

using System.Reflection;
using Niskala.Interop.Power;
using Niskala.Optimizer.Battery;

namespace Niskala.Optimizer.Tests;

public sealed class ChargeLimitTests
{
    private const uint OnLine = BatteryNative.PowerOnLine;
    private const uint Charging = BatteryNative.PowerCharging;
    private const uint Discharging = BatteryNative.PowerDischarging;

    [Theory]
    [InlineData(80, 80)]
    [InlineData(50, 50)]
    [InlineData(40, 50)]
    [InlineData(95, 80)]
    [InlineData(62, 60)]
    [InlineData(62.5, 65)]
    [InlineData(73, 75)]
    [InlineData(double.NaN, 80)]
    public void A_limit_snaps_to_five_percent_steps_between_50_and_80(double value, int expected) =>
        Assert.Equal(expected, ChargeLimit.Snap(value));

    [Fact]
    public void The_presets_run_from_50_to_80_in_steps_of_five_and_resume_five_below()
    {
        Assert.Equal([50, 55, 60, 65, 70, 75, 80], ChargeLimit.Presets);
        Assert.All(ChargeLimit.Presets, p => Assert.Equal(p, ChargeLimit.Snap(p)));
        Assert.Equal(75, ChargeLimit.ResumeBelow(80));
        Assert.Equal(45, ChargeLimit.ResumeBelow(50));
        Assert.Equal(ChargeLimit.Maximum, ChargeLimit.Default);
    }

    [Fact]
    public void No_battery_reading_means_no_battery()
    {
        BatteryStatus status = BatteryStatus.From([]);
        Assert.False(status.Present);
        Assert.Equal(ChargeState.NoBattery, status.State);
        Assert.Null(status.Percent);
        Assert.False(status.OnAc);
    }

    [Theory]
    [InlineData(Discharging, 30000u, ChargeState.OnBattery)]
    [InlineData(OnLine | Charging, 30000u, ChargeState.Charging)]
    [InlineData(OnLine, 30000u, ChargeState.Holding)]
    [InlineData(OnLine | Discharging, 30000u, ChargeState.Holding)]
    [InlineData(OnLine, 49800u, ChargeState.Full)]
    public void The_power_state_reads_as_plugged_in_on_battery_or_holding(uint power, uint capacity, ChargeState expected)
    {
        BatteryStatus status = BatteryStatus.From([Reading(power, capacity, 50000)]);
        Assert.Equal(expected, status.State);
        Assert.Equal(expected != ChargeState.OnBattery, status.OnAc);
    }

    [Fact]
    public void The_percentage_comes_from_the_charge_against_the_full_capacity()
    {
        Assert.Equal(17, BatteryStatus.From([Reading(Discharging, 9180, 53950)]).Percent);
        Assert.Equal(60, BatteryStatus.From([Reading(OnLine, 30000, 50000), Reading(OnLine, 30000, 50000)]).Percent);
        Assert.Equal(100, BatteryStatus.From([Reading(OnLine, 60000, 50000)]).Percent);
        Assert.Equal(64, BatteryStatus.From([new BatteryReading(OnLine, 64, 100, 100, 0, RelativeCapacity: true)]).Percent);
        Assert.Null(BatteryStatus.From([Reading(OnLine, BatteryNative.UnknownCapacity, 50000)]).Percent);
        Assert.Null(BatteryStatus.From([Reading(OnLine, 100, 0)]).Percent);
    }

    [Fact]
    public void Conservation_mode_is_found_from_its_mode_bit()
    {
        var device = new FakeEnergyDevice(1u << ConservationController.ConservationBit);
        ChargeCapability capability = new ConservationController(device).Probe();
        Assert.Equal(ChargeControlKind.FixedConservation, capability.Kind);
        Assert.True(capability.IsActive);
        Assert.Equal([ConservationController.ModeQuery], device.Sent);

        Assert.False(new ConservationController(new FakeEnergyDevice(0)).Probe().IsActive);
        Assert.Equal(ChargeCapability.Unsupported, new ConservationController(new FakeEnergyDevice(0) { OpenError = 2 }).Probe());
        Assert.Equal(ChargeCapability.Unsupported, new ConservationController(new FakeEnergyDevice(0) { ShortRead = true }).Probe());
    }

    [Fact]
    public void Turning_conservation_on_sends_the_on_command_and_reads_it_back()
    {
        var device = new FakeEnergyDevice(0);
        ChargeApplyResult result = new ConservationController(device, _ => { }).Apply(enabled: true, limit: 60);

        Assert.Equal(ChargeApplyOutcome.Applied, result.Outcome);
        Assert.True(result.Succeeded);
        Assert.Equal([ConservationController.ModeQuery, ConservationController.ConservationOn, ConservationController.ModeQuery], device.Sent);
    }

    [Fact]
    public void Turning_conservation_off_sends_the_off_command()
    {
        var device = new FakeEnergyDevice(1u << ConservationController.ConservationBit);
        Assert.Equal(ChargeApplyOutcome.Applied, new ConservationController(device, _ => { }).Apply(enabled: false, limit: 80).Outcome);
        Assert.Contains(ConservationController.ConservationOff, device.Sent);
        Assert.DoesNotContain(ConservationController.ConservationOn, device.Sent);
    }

    [Fact]
    public void Rapid_charge_is_turned_off_before_conservation_is_turned_on()
    {
        var device = new FakeEnergyDevice(1u << ConservationController.RapidChargeBit);
        Assert.Equal(ChargeApplyOutcome.Applied, new ConservationController(device, _ => { }).Apply(enabled: true, limit: 60).Outcome);
        Assert.Equal([ConservationController.ModeQuery, ConservationController.RapidChargeOff, ConservationController.ConservationOn, ConservationController.ModeQuery], device.Sent);
    }

    [Fact]
    public void A_mode_already_in_place_is_not_sent_again()
    {
        var device = new FakeEnergyDevice(1u << ConservationController.ConservationBit);
        Assert.Equal(ChargeApplyOutcome.AlreadySet, new ConservationController(device).Apply(enabled: true, limit: 60).Outcome);
        Assert.Equal([ConservationController.ModeQuery], device.Sent);
    }

    [Fact]
    public void A_refused_or_unconfirmed_command_is_reported_honestly()
    {
        var refused = new FakeEnergyDevice(0) { CommandError = 31 };
        ChargeApplyResult failed = new ConservationController(refused, _ => { }).Apply(enabled: true, limit: 60);
        Assert.Equal(ChargeApplyOutcome.Failed, failed.Outcome);
        Assert.Equal(31, failed.Error);
        Assert.False(failed.Succeeded);

        var deaf = new FakeEnergyDevice(0) { IgnoresCommands = true };
        var pauses = new List<TimeSpan>();
        ChargeApplyResult unconfirmed = new ConservationController(deaf, pauses.Add).Apply(enabled: true, limit: 60);
        Assert.Equal(ChargeApplyOutcome.NotConfirmed, unconfirmed.Outcome);
        Assert.Equal(ConservationController.ConfirmAttempts - 1, pauses.Count);
        Assert.All(pauses, p => Assert.Equal(ConservationController.ConfirmDelay, p));

        Assert.Equal(ChargeApplyOutcome.Unsupported, new ConservationController(new FakeEnergyDevice(0) { OpenError = 2 }).Apply(enabled: true, limit: 60).Outcome);
    }

    [Fact]
    public void A_custom_threshold_is_found_from_its_presence_bit()
    {
        Assert.Equal(new ChargeCapability(ChargeControlKind.CustomLimit, null), new ThresholdController(new FakeThresholdDevice(ThresholdController.PresenceBit)).Probe());
        Assert.Equal(ChargeCapability.Unsupported, new ThresholdController(new FakeThresholdDevice(0)).Probe());
        Assert.Equal(ChargeCapability.Unsupported, new ThresholdController(new FakeThresholdDevice(unchecked((int)0xFFFFFFFE))).Probe());
        Assert.Equal(ChargeCapability.Unsupported, new ThresholdController(new FakeThresholdDevice(-1)).Probe());
        Assert.Equal(ChargeCapability.Unsupported, new ThresholdController(new FakeThresholdDevice(ThresholdController.PresenceBit) { StatusError = 2 }).Probe());
    }

    [Theory]
    [InlineData(true, 60, 60)]
    [InlineData(true, 63, 65)]
    [InlineData(true, 95, 80)]
    [InlineData(false, 60, 100)]
    public void A_custom_threshold_receives_the_chosen_percentage_or_100_when_off(bool enabled, int limit, int sent)
    {
        var device = new FakeThresholdDevice(ThresholdController.PresenceBit);
        Assert.Equal(ChargeApplyOutcome.Applied, new ThresholdController(device).Apply(enabled, limit).Outcome);
        Assert.Equal([(ThresholdController.LimitDevice, sent)], device.Sets);
    }

    [Fact]
    public void A_custom_threshold_that_does_not_answer_one_is_not_confirmed()
    {
        Assert.Equal(ChargeApplyOutcome.NotConfirmed, new ThresholdController(new FakeThresholdDevice(ThresholdController.PresenceBit) { SetAnswer = 0 }).Apply(true, 70).Outcome);
        ChargeApplyResult failed = new ThresholdController(new FakeThresholdDevice(ThresholdController.PresenceBit) { SetError = 5 }).Apply(true, 70);
        Assert.Equal((ChargeApplyOutcome.Failed, 5), (failed.Outcome, failed.Error));
        var absent = new FakeThresholdDevice(0);
        Assert.Equal(ChargeApplyOutcome.Unsupported, new ThresholdController(absent).Apply(true, 70).Outcome);
        Assert.Empty(absent.Sets);
    }

    [Fact]
    public void A_desktop_without_a_battery_never_touches_the_firmware()
    {
        using var folder = new TempFolder();
        var probe = new CountingController(ChargeCapability.Unsupported);
        var service = new ChargeLimitService(() => [], [probe], new ChargeLimitStore(folder.File("charge-limit.json")));

        Assert.Equal(ChargeSnapshot.NoBattery, service.Probe());
        Assert.Equal(ChargeApplyOutcome.NoBattery, service.Apply(new ChargeLimitPreference { Enabled = true, Limit = 60 }).Outcome);
        Assert.Equal(0, probe.Probes);
        Assert.Equal(0, probe.Applies);
    }

    [Fact]
    public void The_first_controller_that_answers_is_used()
    {
        using var folder = new TempFolder();
        var custom = new CountingController(ChargeCapability.Unsupported);
        var fixedMode = new CountingController(new ChargeCapability(ChargeControlKind.FixedConservation, false));
        var service = new ChargeLimitService(() => [Reading(OnLine, 30000, 50000)], [custom, fixedMode], new ChargeLimitStore(folder.File("charge-limit.json")));

        ChargeSnapshot snapshot = service.Probe();
        Assert.Equal(ChargeControlKind.FixedConservation, snapshot.Capability.Kind);
        Assert.Equal(ChargeState.Holding, snapshot.Battery.State);

        Assert.True(service.Apply(new ChargeLimitPreference { Enabled = true, Limit = 70 }).Succeeded);
        Assert.Equal(0, custom.Applies);
        Assert.Equal([(true, 70)], fixedMode.Sent);
    }

    [Fact]
    public void The_preference_is_kept_and_sent_again_only_when_it_is_on()
    {
        using var folder = new TempFolder();
        string path = folder.File("charge-limit.json");
        var controller = new CountingController(new ChargeCapability(ChargeControlKind.CustomLimit, null));
        var service = new ChargeLimitService(() => [Reading(OnLine, 30000, 50000)], [controller], new ChargeLimitStore(path));

        Assert.Null(service.ReapplySaved());
        Assert.Empty(controller.Sent);

        service.Remember(new ChargeLimitPreference { Enabled = false, Limit = 63 });
        Assert.Equal(new ChargeLimitPreference { Enabled = false, Limit = 65 }, new ChargeLimitStore(path).Load());
        Assert.Empty(controller.Sent);

        service.Apply(new ChargeLimitPreference { Enabled = true, Limit = 55 });
        Assert.Equal(new ChargeLimitPreference { Enabled = true, Limit = 55 }, new ChargeLimitStore(path).Load());
        Assert.Equal(ChargeApplyOutcome.Applied, service.ReapplySaved()!.Outcome);
        Assert.Equal([(true, 55), (true, 55)], controller.Sent);
    }

    [Fact]
    public void A_missing_or_damaged_preference_file_reads_as_off_at_80()
    {
        using var folder = new TempFolder();
        string path = folder.File("charge-limit.json");
        Assert.Equal(new ChargeLimitPreference(), new ChargeLimitStore(path).Load());
        File.WriteAllText(path, "{ not json");
        Assert.Equal(new ChargeLimitPreference { Enabled = false, Limit = 80 }, new ChargeLimitStore(path).Load());
        File.WriteAllText(path, """{ "enabled": true, "limit": 12 }""");
        Assert.Equal(new ChargeLimitPreference { Enabled = true, Limit = 50 }, new ChargeLimitStore(path).Load());
        Assert.EndsWith(Path.Combine("Niskala", "charge-limit.json"), ChargeLimitStore.DefaultPath, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("IoctlQueryTag", 0x10u)]
    [InlineData("IoctlQueryInformation", 0x11u)]
    [InlineData("IoctlQueryStatus", 0x13u)]
    public void The_battery_control_codes_are_read_access_buffered_codes_of_the_battery_device(string name, uint function)
    {
        const uint batteryDevice = 0x29;
        const uint readAccess = 1;
        uint expected = (batteryDevice << 16) | (readAccess << 14) | (function << 2);
        object? value = typeof(BatteryNative).GetField(name, BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue();
        Assert.Equal(expected, value);
    }

    [Fact]
    public void Reading_the_batteries_of_this_machine_only_reads()
    {
        IReadOnlyList<BatteryReading> readings = BatteryNative.ReadAll();
        BatteryStatus status = BatteryStatus.From(readings);
        Assert.Equal(readings.Count, status.Count);
        Assert.All(readings, r => Assert.True(r.RelativeCapacity || r.FullChargedCapacity > 0));
        Assert.True(status.Percent is null or >= 0 and <= 100);
    }

    private static BatteryReading Reading(uint power, uint capacity, uint full) => new(power, capacity, full, full, 0, RelativeCapacity: false);

    private sealed class FakeEnergyDevice(uint mode) : IConservationDevice
    {
        public List<uint> Sent { get; } = [];

        public int OpenError { get; init; }

        public int CommandError { get; init; }

        public bool ShortRead { get; init; }

        public bool IgnoresCommands { get; init; }

        public uint Mode { get; private set; } = mode;

        public int TryExchange(uint input, out uint output, out uint returned)
        {
            output = 0;
            returned = 0;
            if (OpenError != 0)
            {
                return OpenError;
            }

            Sent.Add(input);
            if (input == ConservationController.ModeQuery)
            {
                output = Mode;
                returned = ShortRead ? 0u : sizeof(uint);
                return 0;
            }

            if (CommandError != 0)
            {
                return CommandError;
            }

            if (!IgnoresCommands)
            {
                Mode = input switch
                {
                    ConservationController.ConservationOn => Mode | (1u << ConservationController.ConservationBit),
                    ConservationController.ConservationOff => Mode & ~(1u << ConservationController.ConservationBit),
                    ConservationController.RapidChargeOff => Mode & ~(1u << ConservationController.RapidChargeBit),
                    _ => Mode,
                };
            }

            return 0;
        }
    }

    private sealed class FakeThresholdDevice(int status) : IThresholdDevice
    {
        public List<(int Device, int Value)> Sets { get; } = [];

        public int StatusError { get; init; }

        public int SetError { get; init; }

        public int SetAnswer { get; init; } = ThresholdController.Confirmed;

        public int TryStatus(int deviceId, out int answer)
        {
            answer = status;
            return StatusError;
        }

        public int TrySet(int deviceId, int value, out int result)
        {
            result = SetAnswer;
            if (SetError != 0)
            {
                return SetError;
            }

            Sets.Add((deviceId, value));
            return 0;
        }
    }

    private sealed class CountingController(ChargeCapability capability) : IChargeController
    {
        public int Probes { get; private set; }

        public int Applies => Sent.Count;

        public List<(bool Enabled, int Limit)> Sent { get; } = [];

        public ChargeCapability Probe()
        {
            Probes++;
            return capability;
        }

        public ChargeApplyResult Apply(bool enabled, int limit)
        {
            Sent.Add((enabled, limit));
            return new ChargeApplyResult(ChargeApplyOutcome.Applied);
        }
    }

    private sealed class TempFolder : IDisposable
    {
        private readonly string _path = Path.Combine(TestRoots.Folder, "charge-" + Guid.NewGuid().ToString("N"));

        public TempFolder() => Directory.CreateDirectory(_path);

        public string File(string name) => Path.Combine(_path, name);

        public void Dispose() => Directory.Delete(_path, recursive: true);
    }
}

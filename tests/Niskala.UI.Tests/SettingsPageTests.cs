using System.Text.RegularExpressions;
using Niskala.Optimizer.Battery;
using Niskala.UI.Services;
using Niskala.UI.ViewModels;

namespace Niskala.UI.Tests;

public sealed class SettingsPageTests
{
    private static readonly string EmDash = ((char)0x2014).ToString();

    private static readonly BatteryStatus Holding = new(1, 64, ChargeState.Holding);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_desktop_shows_no_battery_and_locks_every_control(bool indonesian)
    {
        Strings s = Strings.For(indonesian);
        ChargePanel panel = ChargePanel.From(ChargeSnapshot.NoBattery, new ChargeLimitPreference { Enabled = true, Limit = 60 }, s);

        Assert.False(panel.HasBattery);
        Assert.False(panel.CanControl);
        Assert.False(panel.CanChooseLimit);
        Assert.False(panel.LimitOn);
        Assert.Equal(s.BatteryNone, panel.Note);
        Assert.Equal(s.BatteryNoPercent, panel.Percent);
        Assert.Equal(s.BatteryResumeByFirmware, panel.ResumeText(60, s));
    }

    [Fact]
    public void A_laptop_without_firmware_control_keeps_live_status_but_no_switch()
    {
        Strings s = Strings.For(false);
        ChargePanel panel = ChargePanel.From(new ChargeSnapshot(Holding, ChargeCapability.Unsupported), new ChargeLimitPreference { Enabled = true }, s);

        Assert.True(panel.HasBattery);
        Assert.False(panel.CanControl);
        Assert.False(panel.LimitOn);
        Assert.Equal("64%", panel.Percent);
        Assert.Equal(64, panel.PercentValue);
        Assert.Equal("Holding charge", panel.Power);
        Assert.Equal(s.BatteryUnsupported, panel.Note);
        Assert.Equal("Not supported", panel.Mode);
    }

    [Fact]
    public void A_custom_threshold_unlocks_the_slider_and_shows_the_restart_target()
    {
        Strings s = Strings.For(false);
        ChargePanel panel = ChargePanel.From(
            new ChargeSnapshot(Holding, new ChargeCapability(ChargeControlKind.CustomLimit, null)),
            new ChargeLimitPreference { Enabled = true, Limit = 70 },
            s);

        Assert.True(panel.CanControl);
        Assert.True(panel.CanChooseLimit);
        Assert.True(panel.LimitOn);
        Assert.Equal(s.BatteryCustomNote, panel.Note);
        Assert.Contains("65%", panel.ResumeText(70, s), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    [InlineData(null, true, true)]
    public void A_fixed_conservation_mode_follows_what_the_firmware_reports(bool? active, bool saved, bool expected)
    {
        Strings s = Strings.For(true);
        ChargePanel panel = ChargePanel.From(
            new ChargeSnapshot(Holding, new ChargeCapability(ChargeControlKind.FixedConservation, active)),
            new ChargeLimitPreference { Enabled = saved, Limit = 60 },
            s);

        Assert.True(panel.CanControl);
        Assert.False(panel.CanChooseLimit);
        Assert.Equal(expected, panel.LimitOn);
        Assert.Equal(s.BatteryFixedNote, panel.Note);
        Assert.Equal(s.BatteryResumeByFirmware, panel.ResumeText(60, s));
        Assert.Contains("konservasi", panel.Mode, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, ChargeState.OnBattery, "On battery")]
    [InlineData(false, ChargeState.Charging, "Plugged in, charging")]
    [InlineData(false, ChargeState.Holding, "Holding charge")]
    [InlineData(false, ChargeState.Full, "Plugged in, full")]
    [InlineData(true, ChargeState.OnBattery, "Memakai baterai")]
    [InlineData(true, ChargeState.Charging, "Tercolok, mengisi")]
    [InlineData(true, ChargeState.Holding, "Menahan pengisian")]
    [InlineData(true, ChargeState.NoBattery, "Tanpa baterai")]
    public void The_power_state_is_localized(bool indonesian, ChargeState state, string expected) =>
        Assert.Equal(expected, Strings.For(indonesian).ChargeStateText(state));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_apply_outcome_has_its_own_message(bool indonesian)
    {
        Strings s = Strings.For(indonesian);
        string[] texts =
        [
            s.ChargeApplyText(new ChargeApplyResult(ChargeApplyOutcome.Applied), enabled: true),
            s.ChargeApplyText(new ChargeApplyResult(ChargeApplyOutcome.Applied), enabled: false),
            s.ChargeApplyText(new ChargeApplyResult(ChargeApplyOutcome.AlreadySet), enabled: true),
            s.ChargeApplyText(new ChargeApplyResult(ChargeApplyOutcome.Unsupported), enabled: true),
            s.ChargeApplyText(new ChargeApplyResult(ChargeApplyOutcome.NoBattery), enabled: true),
            s.ChargeApplyText(new ChargeApplyResult(ChargeApplyOutcome.NotConfirmed), enabled: true),
            s.ChargeApplyText(new ChargeApplyResult(ChargeApplyOutcome.Failed, 31), enabled: true),
        ];
        Assert.Equal(texts.Length, texts.Distinct().Count());
        Assert.Contains("31", texts[^1], StringComparison.Ordinal);
        Assert.All(texts, t => Assert.False(string.IsNullOrWhiteSpace(t)));
    }

    [Fact]
    public void The_fixed_mode_note_admits_the_firmware_range_and_that_the_level_is_not_sent()
    {
        Assert.Contains("55-60%", Strings.For(false).BatteryFixedNote, StringComparison.Ordinal);
        Assert.Contains("75-80%", Strings.For(false).BatteryFixedNote, StringComparison.Ordinal);
        Assert.Contains("cannot send", Strings.For(false).BatteryFixedNote, StringComparison.Ordinal);
        Assert.Contains("tidak bisa mengirim", Strings.For(true).BatteryFixedNote, StringComparison.Ordinal);
    }

    [Fact]
    public void The_preset_buttons_and_slider_match_the_allowed_range()
    {
        string page = Repo.Read("src", "Niskala.UI", "Views", "SettingsPage.xaml");
        int start = page.IndexOf("x:Name=\"LimitPresets\"", StringComparison.Ordinal);
        string presets = page[start..page.IndexOf("</views:WrapPanel>", start, StringComparison.Ordinal)];
        int[] shown = [.. Regex.Matches(presets, "Content=\"(?<p>[0-9]+)%\"").Select(m => int.Parse(m.Groups["p"].Value, System.Globalization.CultureInfo.InvariantCulture))];
        Assert.Equal(ChargeLimit.Presets, shown);
        int[] tags = [.. Regex.Matches(presets, "Tag=\"(?<i>[0-9]+)\"").Select(m => int.Parse(m.Groups["i"].Value, System.Globalization.CultureInfo.InvariantCulture))];
        Assert.Equal(Enumerable.Range(0, ChargeLimit.Presets.Count), tags);
        Assert.All(tags, i => Assert.Contains($"IsChecked=\"{{x:Bind services:Format.Same(ViewModel.PresetIndex, {i}), Mode=OneWay}}\"", presets, StringComparison.Ordinal));
        Assert.Equal(ChargeLimit.Presets.Count, Regex.Count(presets, "Click=\"OnPresetClick\""));
        Assert.Contains("ViewModel.PresetIndex = index;", Repo.Read("src", "Niskala.UI", "Views", "SettingsPage.xaml.cs"), StringComparison.Ordinal);

        Assert.Contains("Value=\"{x:Bind ViewModel.Limit, Mode=TwoWay}\"", page, StringComparison.Ordinal);
        Assert.Contains("SnapsTo=\"StepValues\"", page, StringComparison.Ordinal);
        Assert.Contains("IsOn=\"{x:Bind ViewModel.IsLimitOn, Mode=TwoWay}\" IsEnabled=\"{x:Bind ViewModel.CanControl, Mode=OneWay}\"", page, StringComparison.Ordinal);
        Assert.Equal(1 + ChargeLimit.Presets.Count, Regex.Count(page, "IsEnabled=\"\\{x:Bind ViewModel.CanChooseLimit, Mode=OneWay\\}\""));
        Assert.Equal(6, SettingsViewModel.PresetIndexOf(80));
        Assert.Equal(0, SettingsViewModel.PresetIndexOf(50));
        Assert.Equal(2, SettingsViewModel.PresetIndexOf(61));
    }

    [Fact]
    public void The_charge_limit_is_sent_again_at_start_and_the_status_refreshes_only_while_shown()
    {
        string app = Repo.Read("src", "Niskala.UI", "App.xaml.cs");
        Assert.Contains("await _services.Settings.ReapplyOnStartAsync();", app, StringComparison.Ordinal);
        string page = Repo.Read("src", "Niskala.UI", "Views", "SettingsPage.xaml.cs");
        Assert.Contains("viewModel.StartLive();", page, StringComparison.Ordinal);
        Assert.Contains("viewModel.StopLive();", page, StringComparison.Ordinal);
        Assert.Contains("new Attachment(", page, StringComparison.Ordinal);
        string model = Repo.Read("src", "Niskala.UI", "ViewModels", "SettingsViewModel.cs");
        Assert.Contains("Task.Run(charge.Probe)", model, StringComparison.Ordinal);
        Assert.Contains("Task.Run(() => charge.Apply(preference))", model, StringComparison.Ordinal);
        Assert.Equal(TimeSpan.FromSeconds(5), SettingsViewModel.LiveInterval);
    }

    [Fact]
    public void The_settings_texts_and_page_avoid_em_dashes()
    {
        Assert.DoesNotContain(EmDash, Repo.Read("src", "Niskala.UI", "Services", "Strings.Settings.cs"), StringComparison.Ordinal);
        Assert.DoesNotContain(EmDash, Repo.Read("src", "Niskala.UI", "Views", "SettingsPage.xaml"), StringComparison.Ordinal);
        Assert.DoesNotContain(EmDash, Repo.Read("src", "Niskala.UI", "ViewModels", "UpdatesViewModel.cs"), StringComparison.Ordinal);
    }
}

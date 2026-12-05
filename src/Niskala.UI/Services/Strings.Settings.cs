using Niskala.Optimizer.Battery;

namespace Niskala.UI.Services;

public sealed partial class Strings
{
    public static IReadOnlyList<string> SettingsKeywords { get; } =
    [
        "settings", "pengaturan", "theme", "tema", "dark", "gelap", "light", "terang", "language", "bahasa",
        "battery", "baterai", "update", "pembaruan", "about", "tentang", "version", "versi",
    ];

    public static IReadOnlyList<string> BatteryKeywords { get; } =
        ["battery", "baterai", "charge", "charging", "pengisian", "cas", "limit", "batas", "conservation", "konservasi"];

    public string NavSettings => T("Settings", "Pengaturan");
    public string SettingsSubtitle => T(
        "Appearance, language, battery charging and updates in one place.",
        "Tampilan, bahasa, pengisian baterai, dan pembaruan dalam satu tempat.");

    public string SettingsAppearanceTitle => T("Appearance & Language", "Tampilan & Bahasa");
    public string SettingsAppearanceHint => T("Applies at once, no restart needed.", "Langsung berlaku tanpa memulai ulang.");
    public string SettingsTheme => T("Theme", "Tema");
    public string SettingsThemeDark => T("Dark", "Gelap");
    public string SettingsThemeLight => T("Light", "Terang");
    public string SettingsLanguage => T("Language", "Bahasa");
    public string SettingsEnglish => "English";
    public string SettingsIndonesian => "Bahasa Indonesia";

    public string BatteryTitle => T("Battery Charge Limit", "Batas Pengisian Baterai");
    public string BatterySubtitle => T(
        "Stops charging at a chosen level to slow battery wear on a laptop that stays plugged in.",
        "Menghentikan pengisian di level pilihan untuk memperlambat keausan baterai pada laptop yang sering tercolok.");
    public string BatterySwitch => T("Limit charging", "Batasi pengisian");
    public string BatteryLevelLabel => T("Battery", "Baterai");
    public string BatteryPowerLabel => T("Power", "Daya");
    public string BatteryModeLabel => T("Hardware control", "Kontrol perangkat keras");
    public string BatteryPresetsLabel => T("Quick presets", "Preset cepat");
    public string BatteryReading => T("Reading the battery…", "Membaca baterai…");
    public string BatteryApplying => T("Sending the setting to the firmware…", "Mengirim pengaturan ke firmware…");
    public string BatteryNoPercent => T("n/a", "t/a");
    public string BatteryNone => T(
        "No battery was detected, so the charge limit stays off. This is normal on a desktop PC.",
        "Baterai tidak terdeteksi, jadi batas pengisian tetap mati. Ini wajar pada PC desktop.");
    public string BatteryUnsupported => T(
        "The firmware of this laptop offers no charge control that Niskala can use. The battery status above stays live.",
        "Firmware laptop ini tidak menyediakan kontrol pengisian yang bisa dipakai Niskala. Status baterai di atas tetap diperbarui.");
    public string BatteryCustomNote => T(
        "The firmware accepts a custom stop level, so the level chosen here is sent as is. Niskala sends it again each time it opens.",
        "Firmware menerima level berhenti kustom, jadi level yang dipilih di sini dikirim apa adanya. Niskala mengirimnya lagi setiap kali dibuka.");
    public string BatteryFixedNote => T(
        "The firmware of this laptop only offers a conservation mode whose level is fixed by the manufacturer, often around 55-60% or 75-80% depending on the model. Niskala can turn it on or off, but cannot send the level chosen here.",
        "Firmware laptop ini hanya menyediakan mode konservasi dengan level yang ditetapkan pabrikan, sering sekitar 55-60% atau 75-80% tergantung model. Niskala bisa menyalakan atau mematikannya, tetapi tidak bisa mengirim level yang dipilih di sini.");
    public string BatteryResumeByFirmware => T("The firmware decides when charging starts again.", "Firmware menentukan kapan pengisian dimulai lagi.");

    public string BatteryStopAt(int limit) => T($"Stop charging at {limit}%", $"Berhenti mengisi di {limit}%");

    public string BatteryResumeBelow(int limit) => T(
        $"Restart target: below {limit}%. The firmware has the final say.",
        $"Target mulai mengisi lagi: di bawah {limit}%. Keputusan akhir ada di firmware.");

    public string BatteryPercent(int? percent) => percent is { } value ? $"{value}%" : BatteryNoPercent;

    public string ChargeStateText(ChargeState state) => state switch
    {
        ChargeState.OnBattery => T("On battery", "Memakai baterai"),
        ChargeState.Charging => T("Plugged in, charging", "Tercolok, mengisi"),
        ChargeState.Holding => T("Holding charge", "Menahan pengisian"),
        ChargeState.Full => T("Plugged in, full", "Tercolok, penuh"),
        _ => T("No battery", "Tanpa baterai"),
    };

    public string ChargeModeText(ChargeControlKind kind, bool? active) => kind switch
    {
        ChargeControlKind.CustomLimit => T("Firmware charge threshold, custom level", "Ambang pengisian firmware, level kustom"),
        ChargeControlKind.FixedConservation => active switch
        {
            true => T("Conservation mode, fixed level (on)", "Mode konservasi, level tetap (aktif)"),
            false => T("Conservation mode, fixed level (off)", "Mode konservasi, level tetap (mati)"),
            _ => T("Conservation mode, fixed level", "Mode konservasi, level tetap"),
        },
        _ => T("Not supported", "Tidak didukung"),
    };

    public string ChargeApplyText(ChargeApplyResult result, bool enabled) => result.Outcome switch
    {
        ChargeApplyOutcome.Applied when enabled => T("The charge limit is on.", "Batas pengisian aktif."),
        ChargeApplyOutcome.Applied => T("The charge limit is off; the battery charges fully again.", "Batas pengisian mati; baterai kembali terisi penuh."),
        ChargeApplyOutcome.AlreadySet => T("The firmware already had this setting.", "Firmware sudah memakai pengaturan ini."),
        ChargeApplyOutcome.NoBattery => BatteryNone,
        ChargeApplyOutcome.Unsupported => BatteryUnsupported,
        ChargeApplyOutcome.NotConfirmed => T(
            "The setting was sent, but the firmware did not confirm it. Check the battery status in a minute.",
            "Pengaturan sudah dikirim, tetapi firmware tidak mengonfirmasinya. Periksa status baterai sebentar lagi."),
        _ => T($"The firmware refused the setting (error {result.Error}).", $"Firmware menolak pengaturan (galat {result.Error})."),
    };

    public string SettingsUpdatesTitle => T("Updates & About", "Pembaruan & Tentang");
    public string AboutLicense => T("License: GPL-3.0-only", "Lisensi: GPL-3.0-only");
    public string AboutCopyright => "Copyright (c) 2026 Niskala Project";

    public string PaletteSettings => T("Open settings", "Buka pengaturan");
    public string PaletteSettingsHint => T("Theme, language, battery limit and updates", "Tema, bahasa, batas baterai, dan pembaruan");
    public string PaletteBattery => T("Battery charge limit", "Batas pengisian baterai");
    public string PaletteBatteryHint => T("Stop charging between 50% and 80%", "Hentikan pengisian antara 50% dan 80%");
    public string PaletteTheme => T("Switch theme", "Ganti tema");
    public string PaletteThemeHint => T("Dark or light", "Gelap atau terang");
    public string PaletteLanguage => T("Switch language", "Ganti bahasa");
    public string PaletteLanguageHint => T("English or Bahasa Indonesia", "Bahasa Indonesia atau English");
}

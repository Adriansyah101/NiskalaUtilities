using System.Globalization;
using Niskala.Interop.Devices;
using Niskala.Repair.Drivers;

namespace Niskala.UI.Services;

public sealed partial class Strings
{
    public string NavDisplayDrivers => T("Display Driver Cleaner", "Pembersih Driver Tampilan");
    public string PaletteDisplayDriversHint => T("Remove GPU drivers completely, clear shader caches", "Copot driver GPU tuntas, hapus shader cache");
    public string DriversSubtitle => T(
        "Removes a GPU driver with its packages, services, folders and shader caches. Guardian makes a restore point and journals every file and key.",
        "Mencopot driver GPU beserta paket, layanan, folder, dan shader cache-nya. Guardian membuat titik pemulihan dan mencatat setiap berkas dan kunci.");
    public string DriversSystem => T("This PC", "PC ini");
    public string DriversLog => T("Detection log", "Log deteksi");
    public string DriversVendor => T("GPU vendor", "Vendor GPU");
    public string DriversActions => T("Cleaning", "Pembersihan");
    public string DriversOptions => T("Options", "Opsi");
    public string DriversExpert => T("Expert options", "Opsi ahli");
    public string DriversReset => T("Reset to recommended", "Kembalikan ke rekomendasi");
    public string DriversDetected => T("Detected", "Terdeteksi");
    public string TabGeneral => TabName(OptionTab.General);
    public string DriversScanning => T("Reading display adapters…", "Membaca adaptor tampilan…");
    public string DriversRescan => T("Detect again", "Deteksi ulang");
    public string BootNormal => T("Normal Mode", "Mode Normal");
    public string BootSafe => T("Windows Safe Mode", "Safe Mode Windows");
    public string SafeModeAdvice => T(
        "Windows is in Normal Mode. For the most thorough removal, restart into Safe Mode first; Niskala sets a one-time Safe Mode boot and puts normal boot back on the next start.",
        "Windows sedang di Mode Normal. Untuk pencopotan paling tuntas, restart ke Safe Mode dulu; Niskala mengatur boot Safe Mode sekali pakai dan mengembalikan boot normal pada start berikutnya.");
    public string SafeModeRestart => T("Restart into Safe Mode", "Restart ke Safe Mode");
    public string SafeModeConfirm => T(
        "Set a one-time Safe Mode boot and restart now? Save your work first. The next restart after that goes back to normal by itself.",
        "Atur boot Safe Mode sekali pakai dan restart sekarang? Simpan pekerjaan Anda dulu. Restart berikutnya kembali normal dengan sendirinya.");
    public string SafeModeArmed => T(
        "Safe Mode is set for the next boot and Niskala opens on this page after you sign in. Windows restarts in 15 seconds.",
        "Safe Mode diatur untuk boot berikutnya dan Niskala terbuka di halaman ini setelah Anda masuk. Windows restart dalam 15 detik.");
    public string SafeModeFailed => T("Safe Mode could not be set; nothing was changed.", "Safe Mode tidak bisa diatur; tidak ada yang diubah.");
    public string SafeModeRestored => T("The one-time Safe Mode boot was removed; Windows starts normally next time.", "Boot Safe Mode sekali pakai sudah dihapus; Windows start normal berikutnya.");
    public string WuPrevent => T("Prevent Windows Update from downloading drivers automatically", "Cegah Windows Update mengunduh driver otomatis");
    public string WuRestore => T("Restore Windows Update defaults", "Kembalikan bawaan Windows Update");
    public string WuHint => T(
        "Keeps Windows from putting a driver back before you install your own. Recorded by Guardian; History can undo it.",
        "Mencegah Windows memasang driver lagi sebelum Anda memasang driver sendiri. Dicatat Guardian; Riwayat bisa membatalkannya.");
    public string WuApplied => T("Windows Update will not download drivers.", "Windows Update tidak akan mengunduh driver.");
    public string WuDefaults => T("Windows Update downloads drivers again, as Windows does by default.", "Windows Update kembali mengunduh driver, seperti bawaan Windows.");
    public string WuNotChanged => T("Windows Update settings were not changed: ", "Pengaturan Windows Update tidak diubah: ");
    public string CleanAndRestart => T("Clean and restart", "Bersihkan dan restart");
    public string CleanAndRestartHint => T("Highly recommended", "Sangat disarankan");
    public string CleanNoRestart => T("Clean and do NOT restart", "Bersihkan TANPA restart");
    public string CleanNoRestartHint => T("Use with caution", "Gunakan dengan hati-hati");
    public string CleanShutdown => T("Clean and shutdown", "Bersihkan dan matikan");
    public string CleanShutdownHint => T("For installing new hardware", "Untuk memasang perangkat keras baru");
    public string CleanShaderOnly => T("Clean Shader Cache Only", "Bersihkan Shader Cache Saja");
    public string CleanShaderOnlyHint => T("The active display driver stays", "Driver tampilan aktif tetap terpasang");
    public string DriversWorking => T("Working… do not turn the PC off.", "Sedang bekerja… jangan matikan PC.");
    public string DriversDone => T("Done. Install the new driver after the restart.", "Selesai. Pasang driver baru setelah restart.");
    public string DriversDoneNoRestart => T("Done. Restart Windows before you install a new driver.", "Selesai. Restart Windows sebelum memasang driver baru.");
    public string CacheDone => T("Shader caches cleared. Games rebuild them on the next start.", "Shader cache dibersihkan. Game membuatnya lagi saat dijalankan.");

    public string ModeConfirm(CleanMode mode, string vendor) => mode switch
    {
        CleanMode.CleanAndRestart => T(
            $"Remove every {vendor} display driver and restart? The screen may go dark for a moment; Windows restarts 15 seconds after cleaning.",
            $"Copot semua driver tampilan {vendor} lalu restart? Layar bisa gelap sesaat; Windows restart 15 detik setelah pembersihan."),
        CleanMode.CleanAndShutdown => T(
            $"Remove every {vendor} display driver and shut down? Use this before you swap the graphics card.",
            $"Copot semua driver tampilan {vendor} lalu matikan PC? Gunakan ini sebelum mengganti kartu grafis."),
        CleanMode.CleanWithoutRestart => T(
            $"Remove every {vendor} display driver without a restart? Some files stay in use until Windows restarts.",
            $"Copot semua driver tampilan {vendor} tanpa restart? Sebagian berkas tetap terpakai sampai Windows restart."),
        _ => T(
            $"Delete the DirectX, Vulkan and {vendor} shader caches? The driver stays installed.",
            $"Hapus shader cache DirectX, Vulkan, dan {vendor}? Driver tetap terpasang."),
    };

    public string ModeAction(CleanMode mode) => mode switch
    {
        CleanMode.CleanAndRestart => CleanAndRestart,
        CleanMode.CleanWithoutRestart => CleanNoRestart,
        CleanMode.CleanAndShutdown => CleanShutdown,
        _ => CleanShaderOnly,
    };

    public string PowerPending(CleanMode mode) => mode == CleanMode.CleanAndShutdown
        ? T("Windows shuts down in 15 seconds.", "Windows mati dalam 15 detik.")
        : T("Windows restarts in 15 seconds.", "Windows restart dalam 15 detik.");

    public string DriversFailures(int failures) => T(
        $"Finished with {failures} step(s) that failed; see the log. History lists every file and key.",
        $"Selesai dengan {failures} langkah gagal; lihat log. Riwayat mencatat setiap berkas dan kunci.");

    public static string VendorName(VendorChoice choice) => choice switch
    {
        VendorChoice.Nvidia => "NVIDIA",
        VendorChoice.Amd => "AMD",
        VendorChoice.Intel => "Intel",
        VendorChoice.Qualcomm => "Qualcomm",
        _ => Current.T("All GPUs", "Semua GPU"),
    };

    public string BootName(BootMode mode) => mode == BootMode.Normal ? BootNormal : BootSafe;

    public string SystemLine(SystemSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        string release = string.IsNullOrWhiteSpace(summary.Release) ? string.Empty : $" {summary.Release}";
        return string.Create(CultureInfo.InvariantCulture, $"{summary.WindowsName} ({summary.ArchitectureName}){release} · build {summary.Build} · {BootName(summary.BootMode)}");
    }

    public string TabName(OptionTab tab) => tab switch
    {
        OptionTab.General => T("General", "Umum"),
        OptionTab.Nvidia => "NVIDIA",
        OptionTab.Amd => "AMD",
        OptionTab.Intel => "Intel",
        _ => "Qualcomm",
    };

    public string OptionLabel(DriverOption option) => option switch
    {
        DriverOption.RemoveMonitors => T("Remove active and inactive monitors (recommended)", "Hapus monitor aktif dan nonaktif (disarankan)"),
        DriverOption.ResetDisplayScaling => T("Also reset the saved display scaling (text and icon size)", "Reset juga skala tampilan tersimpan (ukuran teks dan ikon)"),
        DriverOption.CreateRestorePoint => T("Make a System Restore point first", "Buat titik System Restore dulu"),
        DriverOption.RemoveVulkanRuntime => T("Remove the Vulkan Runtime", "Hapus Vulkan Runtime"),
        DriverOption.RememberLastGpu => T("Remember the last chosen GPU", "Ingat GPU terakhir yang dipilih"),
        DriverOption.SafeModePrompt => T("Suggest Safe Mode before a full removal", "Sarankan Safe Mode sebelum pencopotan penuh"),
        DriverOption.NvidiaInstallerFolder => T(@"Remove the C:\NVIDIA installer folder", @"Hapus folder installer C:\NVIDIA"),
        DriverOption.NvidiaPhysX => T("Remove PhysX", "Hapus PhysX"),
        DriverOption.Nvidia3DTvPlay => T("Remove 3DTV Play", "Hapus 3DTV Play"),
        DriverOption.NvidiaApp => T("Remove GeForce Experience / NVIDIA App", "Hapus GeForce Experience / NVIDIA App"),
        DriverOption.NvidiaBroadcast => T("Remove NVIDIA Broadcast", "Hapus NVIDIA Broadcast"),
        DriverOption.NvidiaStorePanel => T("(DCH) Remove the NVIDIA Control Panel Store package", "(DCH) Hapus paket Store NVIDIA Control Panel"),
        DriverOption.NvidiaShaderCache => T("Remove the NVIDIA shader cache", "Hapus shader cache NVIDIA"),
        DriverOption.KeepNvidiaProfiles => T("Keep NVIDIA Control Panel global and program settings", "Pertahankan pengaturan global dan program NVIDIA Control Panel"),
        DriverOption.AmdInstallerFolder => T(@"Remove the C:\AMD installer folder", @"Hapus folder installer C:\AMD"),
        DriverOption.AmdPciFilter => T("Remove the AMDKMPFD filter driver (back up chipset drivers first)", "Hapus filter driver AMDKMPFD (cadangkan driver chipset dulu)"),
        DriverOption.AmdAudioBus => T("Remove the AMD Audio Bus", "Hapus AMD Audio Bus"),
        DriverOption.AmdShaderCache => T("Remove the AMD shader cache", "Hapus shader cache AMD"),
        DriverOption.AmdStorePanel => T("(DCH) Remove the AMD Software Store package", "(DCH) Hapus paket Store AMD Software"),
        DriverOption.IntelStorePanel => T("(DCH) Remove the Intel Control Panel Store package", "(DCH) Hapus paket Store Intel Control Panel"),
        DriverOption.IntelGraphicsSoftware => T("Remove Intel Arc Control / Intel Graphics Software", "Hapus Intel Arc Control / Intel Graphics Software"),
        DriverOption.IntelLevelZero => T("Remove the Intel oneAPI Level Zero SDK", "Hapus Intel oneAPI Level Zero SDK"),
        DriverOption.IntelEnduranceGaming => T("Remove Intel Endurance Gaming", "Hapus Intel Endurance Gaming"),
        DriverOption.IntelNpu => T("Remove the Intel NPU", "Hapus Intel NPU"),
        DriverOption.QualcommStorePanel => T("(DCH) Remove the Snapdragon Control Panel Store package", "(DCH) Hapus paket Store Snapdragon Control Panel"),
        DriverOption.QualcommNpu => T("Remove the Qualcomm Hexagon NPU", "Hapus Qualcomm Hexagon NPU"),
        _ => T("Remove the PC maker's driver extensions installed on the GPU", "Hapus ekstensi driver pabrikan PC yang terpasang di GPU"),
    };

    public string OptionWarning(DriverOption option) => option switch
    {
        DriverOption.AmdPciFilter => T(
            "Only runs with a restart or shutdown. The PCI bridges fall back to the Windows driver.",
            "Hanya berjalan bersama restart atau shutdown. Bridge PCI kembali memakai driver Windows."),
        DriverOption.IntelOemExtensions or DriverOption.QualcommOemExtensions => T(
            "Riskier on laptops: without them, features can be missing or the GPU may not start (Code 31). Reinstall your PC maker's driver package to bring them back.",
            "Lebih berisiko di laptop: tanpanya fitur bisa hilang atau GPU tidak mau jalan (Code 31). Pasang ulang paket driver pabrikan PC untuk mengembalikannya."),
        _ => string.Empty,
    };

    public string LogOs(SystemSummary summary) => T($"Detected operating system: {SystemLine(summary)}", $"Sistem operasi terdeteksi: {SystemLine(summary)}");

    public string LogNotSafeMode => T("Not running in Safe Mode", "Tidak berjalan di Safe Mode");

    public string LogNoGpu => T("No display adapter was found", "Tidak ada adaptor tampilan yang ditemukan");

    public IReadOnlyList<string> LogAdapter(DisplayAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        string n = adapter.Number.ToString(CultureInfo.InvariantCulture);
        var lines = new List<string>
        {
            T($"GPU #{n} - Detected: {adapter.Name}", $"GPU #{n} - Terdeteksi: {adapter.Name}"),
            T($"GPU #{n} - Vendor: {VendorOf(adapter.Vendor)}", $"GPU #{n} - Vendor: {VendorOf(adapter.Vendor)}"),
            $"GPU #{n} - DeviceID: {adapter.DeviceId}",
        };
        Add(lines, $"GPU #{n} - VBIOS: ", adapter.Bios);
        Add(lines, T($"GPU #{n} - Driver version: ", $"GPU #{n} - Versi driver: "), adapter.DriverVersion);
        Add(lines, $"GPU #{n} - INF: ", adapter.InfName);
        Add(lines, T($"GPU #{n} - INF section: ", $"GPU #{n} - Bagian INF: "), adapter.InfSection);
        return lines;

        static void Add(List<string> lines, string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                lines.Add(label + value);
            }
        }
    }

    public static string VendorOf(GpuVendor vendor) => vendor == GpuVendor.Unknown
        ? Current.T("Other", "Lainnya")
        : VendorName(GpuVendors.ChoiceFor(vendor));

    public string LogUpdatePolicy(bool prevented) => prevented
        ? T("Windows Update: driver downloads are blocked", "Windows Update: unduhan driver diblokir")
        : T("Windows Update: driver downloads are allowed", "Windows Update: unduhan driver diizinkan");

    public string LogPlan(DriverCleanPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return T(
            $"Plan: {plan.Adapters.Count} adapter(s), {plan.Packages.Count} driver package(s), {plan.Monitors.Count} monitor(s), {plan.Programs.Count + plan.StorePackages.Count} app(s), {plan.Leftovers.Count} folder(s) and key(s), {plan.Caches.Count} cache folder(s)",
            $"Rencana: {plan.Adapters.Count} adaptor, {plan.Packages.Count} paket driver, {plan.Monitors.Count} monitor, {plan.Programs.Count + plan.StorePackages.Count} aplikasi, {plan.Leftovers.Count} folder dan kunci, {plan.Caches.Count} folder cache");
    }

    public string PlanNoteText(PlanNote note) => note switch
    {
        PlanNote.NoAdapters => T("No adapter of this vendor is present; leftovers are still cleaned.", "Tidak ada adaptor vendor ini; sisa tetap dibersihkan."),
        PlanNote.PciFilterNeedsRestart => T("AMDKMPFD is skipped: it needs a restart or shutdown.", "AMDKMPFD dilewati: perlu restart atau shutdown."),
        PlanNote.OemExtensionsKept => T("PC maker's driver extensions are kept (Expert option off).", "Ekstensi driver pabrikan PC dipertahankan (opsi ahli mati)."),
        _ => T("Not in Safe Mode: some files may stay in use until the restart.", "Tidak di Safe Mode: sebagian berkas mungkin masih terpakai sampai restart."),
    };

    public string StepName(DriverStep step) => step switch
    {
        DriverStep.RestorePoint => T("Restore point", "Titik pemulihan"),
        DriverStep.Processes => T("Stopped processes", "Proses dihentikan"),
        DriverStep.Programs => T("Program", "Program"),
        DriverStep.StorePackages => T("Store package", "Paket Store"),
        DriverStep.Devices => T("Display adapter", "Adaptor tampilan"),
        DriverStep.Packages => T("Driver package", "Paket driver"),
        DriverStep.Monitors => T("Monitor", "Monitor"),
        DriverStep.Leftovers => T("Folders, keys and services", "Folder, kunci, dan layanan"),
        DriverStep.Caches => T("Shader caches", "Shader cache"),
        _ => T("Power", "Daya"),
    };

    public string OutcomeName(StepOutcome outcome) => outcome switch
    {
        StepOutcome.Started => T("started", "dimulai"),
        StepOutcome.Done => T("done", "selesai"),
        StepOutcome.Skipped => T("skipped", "dilewati"),
        _ => T("failed", "gagal"),
    };

    public string LogEntry(DriverLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        string detail = string.IsNullOrWhiteSpace(entry.Detail) ? string.Empty : $" ({entry.Detail})";
        return $"{StepName(entry.Step)}: {entry.Subject} - {OutcomeName(entry.Outcome)}{detail}";
    }
}

namespace Niskala.UI.Services;

public sealed partial class Strings
{
    public string SettingsTabGeneral => T("General", "Umum");
    public string SettingsTabPower => T("Power & Battery", "Daya & Baterai");
    public string SettingsTabIntegrations => T("Integrations & Safety", "Integrasi & Keamanan");
    public string SettingsTabUpdates => T("Updates & About", "Pembaruan & Tentang");

    public string SettingsTabName(SettingsTab tab) => tab switch
    {
        SettingsTab.Power => SettingsTabPower,
        SettingsTab.Integrations => SettingsTabIntegrations,
        SettingsTab.Updates => SettingsTabUpdates,
        _ => SettingsTabGeneral,
    };

    public string SafeModeBehaviorTitle => T("Windows Safe Mode", "Safe Mode Windows");
    public string SafeModeOpenDrivers => T("Open Display Driver Cleaner when Windows starts in Safe Mode", "Buka Pembersih Driver Tampilan saat Windows mulai di Safe Mode");
    public string SafeModeOpenDriversHint => T(
        "A Safe Mode boot armed from Display Driver Cleaner always returns to that page.",
        "Boot Safe Mode yang diatur dari Pembersih Driver Tampilan selalu kembali ke halaman itu.");
    public string LocalDataTitle => T("Local data", "Data lokal");
    public string LocalDataHint => T(
        "Logs and Guardian backups are kept in %LocalAppData%\\Niskala.",
        "Log dan cadangan Guardian disimpan di %LocalAppData%\\Niskala.");
    public string OpenLogsFolder => T("Open logs folder", "Buka folder log");
    public string OpenBackupsFolder => T("Open backups folder", "Buka folder cadangan");

    public string FolderOpenFailed(int error) => T($"The folder could not be opened (error {error}).", $"Folder tidak bisa dibuka (galat {error}).");

    public string IntegrationsShellTitle => T("Explorer & installers", "Explorer & installer");
    public string GuardianSafetyTitle => T("Guardian safety", "Pengaman Guardian");
    public string RestorePointDefault => T("Make a restore point before cleaning", "Buat titik pemulihan sebelum membersihkan");
    public string RestorePointDefaultHint => T(
        "Sets the starting choice on Quick Scan, Selective Clean and Registry Integrity. Display Driver Cleaner keeps its own option.",
        "Menentukan pilihan awal di Pindai Cepat, Pembersih Selektif, dan Integritas Registri. Pembersih Driver Tampilan punya opsinya sendiri.");
    public string ExclusionsSummaryTitle => T("Registry Integrity exclusions", "Pengecualian Integritas Registri");
    public string ExclusionsManage => T("Manage in Registry Integrity", "Kelola di Integritas Registri");

    public string CleanOptions => T("Clean options", "Opsi pembersihan");
    public string ScanOptions => T("Scan options", "Opsi pindai");
    public string OptionsAndExclusions => T("Options & exclusions", "Opsi & pengecualian");
    public string ScheduleButton => T("Schedule", "Jadwal");
    public string TrackerOptions => T("Tracker options", "Opsi pemantau");
    public string ViewOptions => T("View options", "Opsi tampilan");
    public string FilterOptions => T("Filter options", "Opsi filter");
    public string SuspendOptions => T("Suspend options", "Opsi jeda");
    public string RepairSourceButton => T("Repair source", "Sumber perbaikan");
    public string DriverOptionsButton => T("Driver options", "Opsi driver");
    public string PermanentActive => T("Permanent delete is on", "Hapus permanen aktif");
    public string ScheduleActive => T("A schedule is on", "Jadwal aktif");

    public string AppsSourcesTitle => T("Show apps from", "Tampilkan aplikasi dari");
    public string SourceRegistry => T("Registry (Win32)", "Registri (Win32)");
    public string SourceMsi => T("Windows Installer (MSI)", "Windows Installer (MSI)");
    public string SourceStore => T("Microsoft Store", "Microsoft Store");
    public string MeasureFolders => T("Measure folder sizes", "Hitung ukuran folder");
    public string MeasureFoldersHint => T(
        "Off skips the disk walk; sizes the apps report themselves still show.",
        "Jika mati, folder tidak dipindai; ukuran yang dilaporkan aplikasi tetap tampil.");

    public string HideMicrosoftItems => T("Hide Microsoft items", "Sembunyikan item Microsoft");
    public string HideWindowsItems => T("Hide items in the Windows folder", "Sembunyikan item di folder Windows");
    public string HideProtectedProcesses => T("Hide processes that cannot be paused", "Sembunyikan proses yang tidak bisa dijeda");
    public string ResumeOnExitOption => T("Resume everything when Niskala closes", "Lanjutkan semua saat Niskala ditutup");

    public string ExclusionsTitle => T("Ignored entries", "Entri yang diabaikan");
    public string ExclusionsEmpty => T("No ignored entries.", "Tidak ada entri yang diabaikan.");
    public string ExclusionRestore => T("Restore", "Pulihkan");

    public string ExclusionRestored(string path) => T($"Back in the scan: {path}", $"Kembali ke pemindaian: {path}");

    public string SafetyTitle => T("Safety", "Pengaman");
    public string SafeModeStatusLabel => T("Safe Mode", "Safe Mode");
    public string SafeModeRunning => T("Running in Safe Mode", "Berjalan di Safe Mode");
    public string SafeModeNormal => T("Normal Mode", "Mode Normal");
    public string RestorePointStatusLabel => T("Restore point", "Titik pemulihan");
    public string UpdateBlockStatusLabel => T("Windows Update block", "Blokir Windows Update");
    public string StatusOn => T("On", "Aktif");
    public string StatusOff => T("Off", "Nonaktif");

    public string OnOff(bool on) => on ? StatusOn : StatusOff;
}

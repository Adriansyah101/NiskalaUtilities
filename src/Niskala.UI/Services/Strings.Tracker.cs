namespace Niskala.UI.Services;

public sealed partial class Strings
{
    public string InstallerDetectedTitle => T("New installer detected — record this install?", "Installer baru terdeteksi — rekam instalasi ini?");

    public string InstallerDetectedBody(string name, string path) => T(
        $"{name} started from {path}. Niskala closes it and starts it again with recording on, so every change it makes lands in an install log.",
        $"{name} dijalankan dari {path}. Niskala menutupnya lalu menjalankannya lagi dengan perekaman aktif, jadi setiap perubahannya masuk ke log instalasi.");

    public string StartRecording => T("Start recording", "Mulai rekam");

    public string InstallerRestartConfirm(string name) => T(
        $"{name} is open now. Niskala closes it (and its setup windows) and starts it again under recording. Anything already chosen in its setup is lost.",
        $"{name} sedang terbuka. Niskala menutupnya (beserta jendela setup-nya) lalu menjalankannya lagi dengan perekaman. Pilihan yang sudah dibuat di setup-nya hilang.");

    public string CloseAndRecord => T("Close and record", "Tutup dan rekam");

    public string FilterCreated => T("Created", "Dibuat");

    public string FilterModified => T("Modified", "Diubah");

    public string FilterDeleted => T("Deleted", "Dihapus");

    public string FilterRegistry => T("Registry", "Registry");

    public string SearchChanges => T("Search paths and values", "Cari path dan nilai");

    public string NoMatchingChanges => T("No recorded change matches this filter.", "Tidak ada perubahan terekam yang cocok dengan filter ini.");

    public string TrackVerbLabel => T("Track install with Niskala", "Rekam instalasi dengan Niskala");

    public string SettingTrackVerb => T("Explorer menu for installers", "Menu Explorer untuk installer");

    public string SettingTrackVerbHint => T(
        "Adds \"Track install with Niskala\" to the right-click menu of .exe and .msi files. It opens Niskala with the installer filled in and recording started.",
        "Menambahkan \"Rekam instalasi dengan Niskala\" ke menu klik kanan berkas .exe dan .msi. Niskala terbuka dengan installer terisi dan perekaman dimulai.");

    public string SettingInstallerWatch => T("Offer to record new installers", "Tawarkan rekam installer baru");

    public string SettingInstallerWatchHint => T(
        "While Niskala is open, an installer started from Downloads or the temporary folder brings up a prompt to record it.",
        "Selama Niskala terbuka, installer yang dijalankan dari Downloads atau folder sementara memunculkan tawaran untuk merekamnya.");

    public string TrackedBadge => T("Tracked", "Terekam");

    public string TrackedHint => T("Its install was recorded; uninstall also removes what the log lists.", "Instalasinya terekam; uninstall juga menghapus yang tercatat di log.");

    public string FilterGames => T("Games", "Game");

    public string FilterTracked => T("Tracked", "Terekam");

    public string StartupBadge => T("Startup", "Startup");

    public string StartupBadgeHint => T("Starts with Windows.", "Berjalan saat Windows mulai.");

    public string DisableAtStartup => T("Disable at startup", "Matikan di startup");

    public string StartupEntriesOf(int count) => T($"{count} startup entries start this app with Windows.", $"{count} entri startup menjalankan aplikasi ini saat Windows mulai.");

    public string StartupDisabledFor(int disabled, int total) => T($"{disabled} of {total} startup entries switched off.", $"{disabled} dari {total} entri startup dimatikan.");

    public string MenuModify => T("Modify / Repair", "Ubah / Perbaiki");

    public string MenuOpenFolder => T("Open install folder", "Buka folder instalasi");

    public string MenuOpenRegistry => T("Open in Registry Editor", "Buka di Registry Editor");

    public string Export => T("Export", "Ekspor");

    public string ExportTitle => T("Export the app list", "Ekspor daftar aplikasi");

    public string ExportCsv => T("CSV table", "Tabel CSV");

    public string ExportJson => T("JSON data", "Data JSON");

    public string ExportHtml => T("HTML page", "Halaman HTML");

    public string ExportSaved(int count, string path) => T($"{count} apps exported to {path}.", $"{count} aplikasi diekspor ke {path}.");

    public string ExportRefused(string path) => T($"Niskala does not write to {path}; pick another folder.", $"Niskala tidak menulis ke {path}; pilih folder lain.");

    public string ExportWrongType => T("Pick a .csv, .json or .html file name.", "Pilih nama berkas .csv, .json, atau .html.");

    public string ExportFailed(string error) => T($"The export could not be saved: {error}", $"Ekspor tidak dapat disimpan: {error}");

    public string ExportFileName => T("installed-apps", "aplikasi-terpasang");
}

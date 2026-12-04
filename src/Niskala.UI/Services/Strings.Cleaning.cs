using Niskala.Cleaner.Registry;
using Niskala.Cleaner.Rules;
using Niskala.Core.Models;
using Niskala.UI.ViewModels;

namespace Niskala.UI.Services;

public sealed partial class Strings
{
    public string Rescan => T("Rescan", "Pindai ulang");
    public string BrowsersOpenTitle => T("Browser still open", "Peramban masih terbuka");
    public string ShowFiles => T("Show the files found", "Tampilkan berkas yang ditemukan");
    public string NoFilesListed => T("No files to list.", "Tidak ada berkas untuk ditampilkan.");
    public string GroupEmpty => T("Nothing found here.", "Tidak ada temuan di sini.");
    public string StartupIdle => T("Scan to list the startup items that slow down sign-in.", "Pindai untuk menampilkan item startup yang memperlambat proses masuk.");
    public string StartupNone => T("No heavy startup items. Sign-in is not held up by anything we can switch off.", "Tidak ada item startup berat. Proses masuk tidak tertahan oleh item yang bisa dimatikan.");
    public string Disable => T("Disable", "Nonaktifkan");
    public string DisabledState => T("Disabled", "Dinonaktifkan");
    public string OpenInResourceControl => T("Open in Resource Control", "Buka di Kendali Kinerja");
    public string SearchRules => T("Search rules", "Cari aturan");
    public string FilterWithFindings => T("With findings", "Ada temuan");
    public string FilterSelected => T("Selected", "Dipilih");
    public string FilterSystem => T("System", "Sistem");
    public string FilterBrowsers => T("Browsers", "Peramban");
    public string SelectSafe => T("Safe caches", "Cache aman");
    public string SelectSafeHint => T("Every cache and temporary-file rule; history, cookies and sessions stay untouched.", "Semua aturan cache dan berkas sementara; riwayat, cookie, dan sesi tidak disentuh.");
    public string NoRulesMatch => T("No rules match this search or filter.", "Tidak ada aturan yang cocok dengan pencarian atau filter ini.");
    public string ChooseRules => T("Choose at least one rule to scan.", "Pilih minimal satu aturan untuk dipindai.");
    public string ToggleGroup => T("Collapse or expand this group", "Ciutkan atau bentangkan grup ini");
    public string KeyPathLabel => T("Key / value", "Kunci / nilai");
    public string RuleNameLabel => T("Firewall rule", "Aturan firewall");
    public string MissingTargetLabel => T("Missing target", "Target hilang");
    public string CopyRegistryPath => T("Copy registry path", "Salin jalur registri");
    public string OpenInRegistryEditor => T("Open in Registry Editor", "Buka di Registry Editor");
    public string IgnoreEntry => T("Ignore entry", "Abaikan entri");
    public string MoreActions => T("More actions", "Tindakan lain");
    public string ClearIgnored => T("Clear ignore list", "Kosongkan daftar abaikan");
    public string PathCopied => T("Path copied to the clipboard.", "Jalur disalin ke clipboard.");
    public string NoChecksOn => T("Turn on at least one check, then scan.", "Aktifkan minimal satu pemeriksaan, lalu pindai.");
    public string CheckOff => T("Off", "Nonaktif");
    public string RegistryHealthy => T("No broken entries in the checks that are on.", "Tidak ada entri rusak pada pemeriksaan yang aktif.");

    public string ShowUninstalled => T("Show uninstalled browsers", "Tampilkan peramban yang tidak terpasang");
    public string NotInstalled => T("Not installed", "Tidak terpasang");

    public string SectionTitle(RuleSection section) => section switch
    {
        RuleSection.CrashesAndReports => T("Crash Dumps & Error Reports", "Crash Dump & Laporan Galat"),
        RuleSection.UpdateAndDelivery => T("Windows Update & Delivery", "Windows Update & Delivery Optimization"),
        RuleSection.Logs => T("System & App Logs", "Log Sistem & Aplikasi"),
        RuleSection.Browser => FilterBrowsers,
        _ => T("Windows Temporary & Caches", "Berkas Sementara & Cache Windows"),
    };

    public static string SectionGlyph(RuleSection section) => section switch
    {
        RuleSection.CrashesAndReports => "",
        RuleSection.UpdateAndDelivery => "",
        RuleSection.Logs => "",
        RuleSection.Browser => "",
        _ => "",
    };

    public string RuleTally(int on, int total) => T(
        $"{Format.Number(on)}/{Format.Number(total)} rules",
        $"{Format.Number(on)}/{Format.Number(total)} aturan");

    public string TraceBadge(PersonalTrace trace) => trace switch
    {
        PersonalTrace.History => T("Erases history", "Menghapus riwayat"),
        PersonalTrace.SignIn => T("Signs you out", "Mengeluarkan akun"),
        PersonalTrace.OpenTabs => T("Closes saved tabs", "Menutup tab tersimpan"),
        _ => string.Empty,
    };

    public string BrowsersStillOpen(IReadOnlyList<string> browsers) => browsers.Count switch
    {
        0 => string.Empty,
        1 => T(
            $"{browsers[0]} is still running, so its profile was skipped. Close it, then rescan.",
            $"{browsers[0]} masih berjalan, jadi profilnya dilewati. Tutup peramban itu, lalu pindai ulang."),
        _ => T(
            $"{JoinNames(browsers, " and ")} are still running, so their profiles were skipped. Close them, then rescan.",
            $"{JoinNames(browsers, " dan ")} masih berjalan, jadi profilnya dilewati. Tutup peramban itu, lalu pindai ulang."),
    };

    public string GroupSubtotal(long bytes, int files, bool scanned) => !scanned
        ? NotScanned
        : files == 0 ? T("nothing found", "tidak ada temuan")
        : T($"{Format.Bytes(bytes)} · {FileCount(files)}", $"{Format.Bytes(bytes)} · {FileCount(files)}");

    public string FileCount(int files) => files == 1 ? T("1 file", "1 berkas") : T($"{Format.Number(files)} files", $"{Format.Number(files)} berkas");

    public string MoreFiles(int count) => T($"+{Format.Number(count)} more", $"+{Format.Number(count)} lainnya");

    public string ImpactBadge(BootImpact impact) => impact switch
    {
        BootImpact.High => T("High", "Tinggi"),
        BootImpact.Medium => T("Medium", "Sedang"),
        BootImpact.Low => T("Low", "Rendah"),
        _ => T("Unknown", "Tak diketahui"),
    };

    public string ProgramSize(long? bytes) => bytes is { } size
        ? T($"Program {Format.Bytes(size)}", $"Program {Format.Bytes(size)}")
        : T("Program size unknown", "Ukuran program tidak diketahui");

    public string SelectionBar(CleanSelection selection) => selection.Measured == 0
        ? T($"{RuleCount(selection.Rules)} selected · scan to measure", $"{RuleCount(selection.Rules)} dipilih · pindai untuk mengukur")
        : T(
            $"{RuleCount(selection.Rules)} selected · {FileCount(selection.Files)} found · {Format.Bytes(selection.Bytes)} to free",
            $"{RuleCount(selection.Rules)} dipilih · {FileCount(selection.Files)} ditemukan · {Format.Bytes(selection.Bytes)} akan dibebaskan");

    public string RuleCount(int rules) => rules == 1 ? T("1 rule", "1 aturan") : T($"{Format.Number(rules)} rules", $"{Format.Number(rules)} aturan");

    public string CheckTitle(IntegrityIssueKind kind) => kind switch
    {
        IntegrityIssueKind.FileAssociation => T("File associations", "Asosiasi berkas"),
        IntegrityIssueKind.SharedDll => T("Shared DLLs", "DLL bersama"),
        IntegrityIssueKind.ComRegistration => T("COM classes", "Kelas COM"),
        IntegrityIssueKind.FirewallRule => T("Firewall rules", "Aturan firewall"),
        _ => T("Service paths", "Jalur layanan"),
    };

    public string FindingCount(int? count) => count switch
    {
        null => NotScanned,
        0 => T("No findings", "Tidak ada temuan"),
        1 => T("1 finding", "1 temuan"),
        _ => T($"{Format.Number(count.Value)} findings", $"{Format.Number(count.Value)} temuan"),
    };

    public string IgnoredCount(int count) => count == 1
        ? T("1 entry ignored", "1 entri diabaikan")
        : T($"{Format.Number(count)} entries ignored", $"{Format.Number(count)} entri diabaikan");

    public string IgnoredOne(string place) => T(
        $"{place} is on the ignore list and will not show up again.",
        $"{place} masuk daftar abaikan dan tidak akan muncul lagi.");

    public string IgnoreCleared(int count) => T(
        $"Ignore list cleared ({Format.Number(count)}). Scan again to see those entries.",
        $"Daftar abaikan dikosongkan ({Format.Number(count)}). Pindai lagi untuk melihat entri itu.");

    public string RegistryEditorFailed(string reason) => T($"Registry Editor did not open: {reason}", $"Registry Editor tidak terbuka: {reason}");

    private static string JoinNames(IReadOnlyList<string> items, string last) =>
        items.Count < 2 ? string.Join(string.Empty, items) : $"{string.Join(", ", items.Take(items.Count - 1))}{last}{items[^1]}";
}

using Niskala.Optimizer.Drives;

namespace Niskala.UI.Services;

public sealed partial class Strings
{
    public string PickerOpen => T("Choose an optimization method", "Pilih metode optimasi");
    public string PickerAuto => T("Auto-select per drive", "Pilih otomatis per drive");
    public string PickerAutoHint => T(
        "Picks the safest, most efficient method for each drive from its media and fragmentation.",
        "Memilih metode paling aman dan efisien untuk tiap drive berdasarkan media dan fragmentasinya.");
    public string PickerMethods => T("Methods", "Metode");
    public string BadgeRecommended => T("Recommended", "Direkomendasikan");
    public string BadgeSuitable => T("Suitable", "Cocok");
    public string BadgeNotAdvisable => T("Not advisable", "Tidak disarankan");
    public string LegendFolder => T("Folder", "Folder");
    public string SummaryFolders => T("Folder indexes", "Indeks folder");
    public string HealthBannerOpen => T("Open drive health", "Buka kesehatan drive");
    public string SaveReport => T("Save Report", "Simpan Laporan");
    public string SaveReportTitle => T("Save the drive report", "Simpan laporan drive");
    public string ReportHtmlFiles => T("HTML report", "Laporan HTML");
    public string ReportJsonFiles => T("JSON report", "Laporan JSON");
    public string ScheduleAcOnly => T("AC power only", "Hanya saat tersambung listrik");
    public string ScheduleThresholdLabel => T("Hard disks from", "Hard disk mulai");
    public string ScheduleThresholdName => T("Minimum fragmentation for scheduled hard disk optimization, in percent", "Fragmentasi minimum untuk optimasi hard disk terjadwal, dalam persen");

    public string MethodName(DriveMethod method) => method == DriveMethod.Trim ? DriveTrim : ModeName(StrategyPicker.ModeOf(method));

    public string MethodHint(DriveMethod method) => method switch
    {
        DriveMethod.Consolidate => T(
            "Packs small free gaps into one large free block at the end of the volume.",
            "Merapatkan celah kosong kecil menjadi satu blok kosong besar di ujung volume."),
        DriveMethod.FullZone => T(
            "Puts programs and libraries on the fast outer zone and archives on the inner zone.",
            "Menaruh program dan pustaka di zona luar yang cepat serta arsip di zona dalam."),
        DriveMethod.Trim => T(
            "Tells the SSD controller which blocks are free so writes stay fast.",
            "Memberi tahu pengendali SSD blok mana yang kosong agar penulisan tetap cepat."),
        _ => T(
            "Joins file fragments with as few writes as possible so the PC stays responsive.",
            "Menyatukan fragmen berkas dengan penulisan seminimal mungkin agar PC tetap responsif."),
    };

    public string BadgeName(MethodBadge badge) => badge switch
    {
        MethodBadge.Recommended => BadgeRecommended,
        MethodBadge.NotAdvisable => BadgeNotAdvisable,
        _ => BadgeSuitable,
    };

    public string MethodNoteText(MethodNote note) => note switch
    {
        MethodNote.SolidStateWear => T(
            "Moving clusters wears an SSD faster and does not make reads any faster.",
            "Memindahkan klaster mempercepat keausan SSD tanpa menambah kecepatan baca."),
        MethodNote.NoTrimOnHardDisk => T("Hard disks gain nothing from TRIM; defragment them instead.", "Hard disk tidak mendapat manfaat dari TRIM; defrag saja."),
        MethodNote.TrimUnsupported => T("This drive does not accept TRIM.", "Drive ini tidak menerima TRIM."),
        MethodNote.LimitedRoom => T(
            "Free space is low, so this method may not be able to place every file.",
            "Ruang kosong sedikit, jadi metode ini mungkin tidak bisa menaruh semua berkas."),
        MethodNote.UnknownMedia => T("The media type is not confirmed, so this drive is only analyzed.", "Jenis media belum pasti, jadi drive ini hanya dianalisis."),
        MethodNote.UnsupportedFileSystem => T("This file system does not allow cluster moves.", "Sistem berkas ini tidak mengizinkan pemindahan klaster."),
        _ => string.Empty,
    };

    public string PickerPrimary(bool auto, DriveMethod method) =>
        auto ? T($"Auto: {MethodName(method)}", $"Otomatis: {MethodName(method)}") : MethodName(method);

    public string PickerAutoNow(DriveMethod method) => T($"For this drive: {MethodName(method)}", $"Untuk drive ini: {MethodName(method)}");

    public string PickerLocked(MethodNote note) => T(
        $"{MethodNoteText(note)} The start button stays locked; choose another method or Auto-select.",
        $"{MethodNoteText(note)} Tombol mulai tetap terkunci; pilih metode lain atau Pilih otomatis.");

    public string PickerCaution(MethodNote note) => T(
        $"{MethodNoteText(note)} You can still start it.",
        $"{MethodNoteText(note)} Anda tetap bisa memulainya.");

    public string HealthBanner(string drive, HealthWarning warnings) => T(
        $"{drive} reports an S.M.A.R.T. warning: {HealthWarnings(warnings)}. Back up important data soon.",
        $"{drive} melaporkan peringatan S.M.A.R.T.: {HealthWarnings(warnings)}. Segera cadangkan data penting.");

    public string InspectorFolders(long bytes) => T(
        $"{Format.Bytes(bytes)} here holds folder indexes.",
        $"{Format.Bytes(bytes)} di sini berisi indeks folder.");

    public string FolderSummary(int folders, long bytes) => $"{Format.Number(folders)} · {Format.Bytes(bytes)}";

    public string ReportFileName(string drive, DateTimeOffset now) =>
        $"{T("Niskala drive report", "Laporan drive Niskala")} {drive.TrimEnd(':')} {now:yyyy-MM-dd}";

    public string ReportSaved(string path) => T($"Report saved to {path}.", $"Laporan disimpan ke {path}.");

    public string ReportRefused(string path) => T(
        $"Niskala does not write reports to {path}. Choose a folder such as Documents.",
        $"Niskala tidak menulis laporan ke {path}. Pilih folder seperti Dokumen.");

    public string ReportWrongType => T("Reports are saved as .html or .json files.", "Laporan disimpan sebagai berkas .html atau .json.");

    public string ReportFailed(string message) => T($"The report could not be saved: {message}", $"Laporan tidak dapat disimpan: {message}");

    public string SchedulePolicyText(SchedulePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        string threshold = policy.MinFragmentedPercent > 0
            ? T($"Hard disks only when at least {policy.MinFragmentedPercent}% of their data is fragmented.", $"Hard disk hanya jika minimal {policy.MinFragmentedPercent}% datanya terfragmentasi.")
            : T("Hard disks at every run.", "Hard disk di setiap jadwal.");
        string power = policy.AcPowerOnly
            ? T("Skipped on battery power.", "Dilewati saat memakai baterai.")
            : T("Also runs on battery power.", "Tetap berjalan saat memakai baterai.");
        return $"{threshold} {power}";
    }

    public ReportText ReportText => new()
    {
        Title = T("Drive report", "Laporan drive"),
        CreatedBy = T("Created by", "Dibuat oleh"),
        Created = T("on", "pada"),
        VolumeSection = SummaryTitle,
        ClustersSection = T("Cluster distribution", "Distribusi klaster"),
        FilesSection = T("Most fragmented files", "Berkas paling terfragmentasi"),
        HealthSection = HealthTitle,
        AttributesSection = AttributesTitle,
        NotAnalyzed = T(
            "This drive has not been analyzed in this session; analyze it to add the cluster distribution and fragmented files.",
            "Drive ini belum dianalisis pada sesi ini; analisis dulu untuk menambahkan distribusi klaster dan berkas terfragmentasi."),
        NoHealth = T("The drive did not report S.M.A.R.T. data.", "Drive tidak melaporkan data S.M.A.R.T."),
        NoFragmented = FragmentsEmpty,
        Label = T("Label", "Label"),
        FileSystem = ColumnFileSystem,
        Media = SummaryMedia,
        Capacity = ColumnCapacity,
        Free = SummaryFree,
        ClusterSize = T("Cluster size", "Ukuran klaster"),
        Trim = "TRIM",
        Analyzed = SummaryAnalyzed,
        Files = ColumnFiles,
        FragmentedFiles = SummaryFragmentedFiles,
        Fragmentation = SummaryShare,
        ExcessFragments = SummaryExcess,
        FreeFragments = SummaryFreeFragments,
        LargestFree = SummaryLargestFree,
        Compressed = SummaryCompressed,
        Reserved = SummaryReserved,
        Folders = SummaryFolders,
        Paging = SummaryPaging,
        Assessment = ColumnAssessment,
        State = T("State", "Keadaan"),
        Clusters = SummaryClusters,
        Size = T("Size", "Ukuran"),
        Share = T("Share", "Porsi"),
        File = T("File", "Berkas"),
        Fragments = T("Fragments", "Fragmen"),
        Status = HealthStatusLabel,
        Warnings = HealthIssues,
        Temperature = HealthTemperature,
        PowerOnHours = HealthHours,
        LifeUsed = HealthWear,
        Spare = HealthSpare,
        Interface = HealthInterface,
        Model = HealthModel,
        Sectors = HealthSectors,
        AttributeId = AttributeId,
        Attribute = AttributeName,
        Current = AttributeCurrent,
        Worst = AttributeWorst,
        Threshold = AttributeThreshold,
        Raw = AttributeRaw,
        Ok = AttributeOk,
        Failing = AttributeFailing,
        Yes = T("Yes", "Ya"),
        No = T("No", "Tidak"),
        Empty = NoValue,
        Language = T("en", "id"),
        Bytes = Format.Bytes,
        Number = Format.Number,
        Percent = Format.Percent,
        When = Format.When,
        StateName = LegendName,
        MediaName = MediaName,
        AssessmentName = AssessmentName,
        HealthName = HealthStatusName,
        WarningName = HealthWarningName,
        AttributeName = AttributeTitle,
        InterfaceName = health => ReportInterface(health),
    };

    public string LegendName(ClusterState state) => state switch
    {
        ClusterState.Free => LegendFree,
        ClusterState.Used => LegendUsed,
        ClusterState.Fragmented => LegendFragmented,
        ClusterState.Archive => LegendArchive,
        ClusterState.MftReserved => LegendReserved,
        ClusterState.Compressed => LegendCompressed,
        ClusterState.Folder => LegendFolder,
        ClusterState.Paging => LegendPaging,
        _ => LegendSystem,
    };

    private string ReportInterface(ReportHealth health)
    {
        string protocol = ProtocolName(health.Protocol);
        if (!health.Bridged)
        {
            return protocol;
        }

        string bridge = health.Bridge is { Length: > 0 } name ? $" {name}" : string.Empty;
        return T($"{protocol} · USB bridge{bridge}", $"{protocol} · bridge USB{bridge}");
    }
}

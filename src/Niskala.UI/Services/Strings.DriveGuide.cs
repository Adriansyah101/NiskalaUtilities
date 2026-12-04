using Niskala.Optimizer.Drives;

namespace Niskala.UI.Services;

public sealed partial class Strings
{
    public string LegendPaging => T("Paging / swap", "Paging / swap");
    public string SummaryPaging => T("Paging / swap files", "Berkas paging / swap");
    public string GuideAnalyzeOnly => T("Analyze only", "Hanya analisis");
    public string GuideAutoToggle => T("Choose the best strategy automatically", "Pilih strategi terbaik secara otomatis");

    public string GoalShortName(StrategyGoal goal) => goal switch
    {
        StrategyGoal.MaximumSpeed => T("Max Speed", "Kecepatan Maks"),
        StrategyGoal.ReclaimSpace => T("Consolidate", "Satukan Ruang"),
        _ => T("Low Impact", "Dampak Ringan"),
    };

    public string GuideDrivesSelected(int count) => count == 1
        ? T("1 drive selected", "1 drive dipilih")
        : T($"{Format.Number(count)} drives selected", $"{Format.Number(count)} drive dipilih");

    public string InspectorPaging(long bytes) => T(
        $"{Format.Bytes(bytes)} here holds paging, hibernation or swap files.",
        $"{Format.Bytes(bytes)} di sini berisi berkas paging, hibernasi, atau swap.");

    public string MapFreeFragments(int count) => T(
        count == 1 ? "1 free-space fragment" : $"{Format.Number(count)} free-space fragments",
        $"{Format.Number(count)} fragmen ruang kosong");

    public string ReasonText(DriveMethod method, StrategyContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        string fragmented = Format.Percent(context.FragmentedPercent ?? 0);
        string free = Format.Percent(context.FreePercent ?? 0);
        string share = Format.Percent((context.LargestFreeShare ?? 0) * 100);
        string gaps = Format.Number(context.FreeFragments ?? 0);
        bool full = method == DriveMethod.FullZone;
        return context.Kind switch
        {
            ReasonKind.NeedsAnalysis => method switch
            {
                DriveMethod.Consolidate => T("Analyze the drive to see how scattered its free space is.", "Analisis drive untuk melihat seberapa terpecah ruang kosongnya."),
                DriveMethod.FullZone => T("Analyze the drive to see how much a full zone pass would gain.", "Analisis drive untuk melihat manfaat penataan zona penuh."),
                _ => T("Analyze the drive to see how much of it is fragmented.", "Analisis drive untuk melihat seberapa banyak yang terfragmentasi."),
            },
            ReasonKind.HeavyFragmentation => full
                ? T($"{fragmented} fragmented: joins files and puts programs on the fast zone.", $"{fragmented} terfragmentasi: menyatukan berkas dan menaruh program di zona cepat.")
                : T($"{fragmented} fragmented: joins files with few writes and leaves zones as they are.", $"{fragmented} terfragmentasi: menyatukan berkas dengan sedikit tulis tanpa menata zona."),
            ReasonKind.LightFragmentation => full
                ? T($"Only {fragmented} fragmented: a full pass mostly reorders files that are already whole.", $"Hanya {fragmented} terfragmentasi: penataan penuh sebagian besar hanya mengurutkan ulang berkas utuh.")
                : T($"{fragmented} fragmented: a quick pass fixes it with little load.", $"{fragmented} terfragmentasi: penataan cepat cukup dengan beban ringan."),
            ReasonKind.AlreadyTidy => full
                ? T($"Only {fragmented} fragmented: a full pass has little left to gain.", $"Hanya {fragmented} terfragmentasi: penataan penuh tidak banyak menambah manfaat.")
                : T($"Only {fragmented} fragmented: there is little to join right now.", $"Hanya {fragmented} terfragmentasi: saat ini hampir tidak ada yang perlu disatukan."),
            ReasonKind.LowFreeSpace => full
                ? T($"Only {free} free: zone placement may not fit every file.", $"Hanya {free} kosong: penempatan zona mungkin tidak muat untuk semua berkas.")
                : T($"Only {free} free: Quick Defrag needs the least room.", $"Hanya {free} kosong: Defrag cepat butuh ruang paling sedikit."),
            ReasonKind.ScatteredFreeSpace => T(
                $"Free space is split into {gaps} gaps; the largest holds only {share} of it.",
                $"Ruang kosong terpecah menjadi {gaps} celah; yang terbesar hanya {share}."),
            ReasonKind.JoinedFreeSpace => T(
                $"The largest free block already holds {share} of the free space.",
                $"Blok kosong terbesar sudah memuat {share} dari ruang kosong."),
            ReasonKind.SolidStateWear => context.IsAnalyzed
                ? T($"{fragmented} fragmented, but an SSD has no seek time; moving data only adds wear.", $"{fragmented} terfragmentasi, tetapi SSD tidak punya waktu cari; memindahkan data hanya menambah aus.")
                : T("An SSD has no seek time; moving data only adds wear.", "SSD tidak punya waktu cari; memindahkan data hanya menambah aus."),
            ReasonKind.SolidStateTrim => T(
                $"Tells the SSD that {Format.Bytes(context.FreeBytes)} is free so writes stay fast.",
                $"Memberi tahu SSD bahwa {Format.Bytes(context.FreeBytes)} kosong agar penulisan tetap cepat."),
            ReasonKind.TrimUnsupported => T("This SSD does not accept TRIM, so there is nothing to send.", "SSD ini tidak menerima TRIM, jadi tidak ada yang dikirim."),
            ReasonKind.HardDiskNoTrim => MethodNoteText(MethodNote.NoTrimOnHardDisk),
            ReasonKind.UnsupportedFileSystem => MethodNoteText(MethodNote.UnsupportedFileSystem),
            _ => MethodNoteText(MethodNote.UnknownMedia),
        };
    }

    public string ReasonText(StrategyGoal goal, StrategyContext context) => ReasonText(StrategyPicker.MethodOf(StrategyGuide.ModeFor(goal)), context);
}

using Niskala.Interop.Shell;

namespace Niskala.UI.Services;

internal static class Pickers
{
    public static nint Owner { get; set; }

    public static string? Installer() =>
        FileDialogNative.PickFile(Owner, Strings.Current.PickInstallerTitle, [(Strings.Current.InstallerFiles, "*.exe;*.msi")]);

    public static string? Folder() => FileDialogNative.PickFolder(Owner, Strings.Current.PickFolderTitle);

    public static string? RepairImage() =>
        FileDialogNative.PickFile(Owner, Strings.Current.PickRepairSourceTitle, [(Strings.Current.WindowsImages, "*.wim;*.esd")]);

    public static SavedFile? Report(string fileName) =>
        FileDialogNative.PickSaveFile(Owner, Strings.Current.SaveReportTitle, fileName, [(Strings.Current.ReportHtmlFiles, "*.html", "html"), (Strings.Current.ReportJsonFiles, "*.json", "json")]);

    public static SavedFile? AppList(string fileName) =>
        FileDialogNative.PickSaveFile(Owner, Strings.Current.ExportTitle, fileName, [(Strings.Current.ExportCsv, "*.csv", "csv"), (Strings.Current.ExportJson, "*.json", "json"), (Strings.Current.ExportHtml, "*.html", "html")]);

    public static string? ProgramOrShortcut() =>
        FileDialogNative.PickFileOrShortcut(Owner, Strings.Current.PickTargetTitle, [(Strings.Current.ProgramsAndShortcuts, "*.exe;*.lnk;*.url")]);
}

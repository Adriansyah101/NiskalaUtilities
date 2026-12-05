using System.Diagnostics;
using Microsoft.Win32;
using Niskala.Core.Commands;
using Niskala.Interop.Processes;
using Niskala.Scanner.Inventory;

namespace Niskala.UI.Services;

internal static class ShellLauncher
{
    private const int ErrorFileNotFound = 2;
    private const int ErrorInvalidParameter = 87;

    private static readonly string Explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

    public static int OpenFolder(string folder) =>
        Directory.Exists(folder) ? Start($"\"{Path.TrimEndingDirectorySeparator(folder)}\"") : ErrorFileNotFound;

    public static int ShowItem(string path)
    {
        if (File.Exists(path))
        {
            return Start($"/select,\"{path}\"");
        }

        return Directory.Exists(path) ? OpenFolder(path)
            : Path.GetDirectoryName(path) is { } parent && Directory.Exists(parent) ? OpenFolder(parent)
            : ErrorFileNotFound;
    }

    private const string RegeditStateKey = @"Software\Microsoft\Windows\CurrentVersion\Applets\Regedit";
    private const string RegeditLastKey = "LastKey";

    public static int OpenRegistryEditor(string? keyPath)
    {
        if (AppCategories.RegistryEditorPath(keyPath) is not { } editorPath)
        {
            return ErrorInvalidParameter;
        }

        try
        {
            using (RegistryKey state = Registry.CurrentUser.CreateSubKey(RegeditStateKey, writable: true))
            {
                state.SetValue(RegeditLastKey, editorPath, RegistryValueKind.String);
            }

            return Run(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "regedit.exe"), "/m");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            return ErrorInvalidParameter;
        }
    }

    public static int RunCommand(string? commandLine)
    {
        ParsedCommand parsed = CommandLineParser.Parse(commandLine, SystemCommandEnvironment.Instance);
        return parsed is { Issue: CommandParseIssue.None, ExecutableExists: true, Executable: { } executable }
            ? Run(executable, parsed.Arguments)
            : ErrorFileNotFound;
    }

    private static int Run(string program, string arguments)
    {
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false });
            return process is null ? ErrorFileNotFound : 0;
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            return ex.NativeErrorCode == 0 ? ErrorFileNotFound : ex.NativeErrorCode;
        }
    }

    public static int OpenLink(string url) =>
        Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? Start($"\"{uri.AbsoluteUri}\"")
            : ErrorInvalidParameter;

    public static bool IsLink(string? url) =>
        url is not null && Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    private static int Start(string arguments) => UnelevatedShell.TryStart(Explorer, $"\"{Explorer}\" {arguments}");
}

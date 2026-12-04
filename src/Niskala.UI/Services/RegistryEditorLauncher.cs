using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.ApplicationModel.DataTransfer;

namespace Niskala.UI.Services;

internal static class RegistryEditorLauncher
{
    public const string AppletKey = @"Software\Microsoft\Windows\CurrentVersion\Applets\Regedit";
    public const string LastKeyValue = "LastKey";
    public const string MultipleInstances = "-m";

    private static readonly string Editor = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "regedit.exe");

    public static string? Open(string lastKey)
    {
        try
        {
            using (RegistryKey applet = Registry.CurrentUser.CreateSubKey(AppletKey))
            {
                applet.SetValue(LastKeyValue, lastKey, RegistryValueKind.String);
            }

            using Process? editor = Process.Start(new ProcessStartInfo(Editor, MultipleInstances) { UseShellExecute = true });
            return null;
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException)
        {
            return ex.Message;
        }
    }
}

internal static class ClipboardText
{
    public static string? TrySet(string text)
    {
        try
        {
            var package = new DataPackage { RequestedOperation = DataPackageOperation.Copy };
            package.SetText(text);
            Clipboard.SetContent(package);
            Clipboard.Flush();
            return null;
        }
        catch (COMException ex)
        {
            return ex.Message;
        }
    }
}

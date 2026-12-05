using Niskala.Core.Models;
using Niskala.Scanner.Steam;

namespace Niskala.Scanner.Inventory;

public static class AppCategories
{
    private const string EditorRoot = "Computer";

    private static readonly (string Short, string Long)[] Hives =
    [
        ("HKLM", "HKEY_LOCAL_MACHINE"),
        ("HKCU", "HKEY_CURRENT_USER"),
        ("HKCR", "HKEY_CLASSES_ROOT"),
        ("HKU", "HKEY_USERS"),
    ];

    public static bool IsGame(InstalledApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.InstallerKind == InstallerKind.Steam || SteamLibrary.AppId(app) is not null;
    }

    public static bool CanModify(InstalledApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return !string.IsNullOrWhiteSpace(app.ModifyPath) && !app.IsProtected;
    }

    public static string? RegistryEditorPath(string? keyPath)
    {
        if (string.IsNullOrWhiteSpace(keyPath))
        {
            return null;
        }

        string path = keyPath.Trim().TrimEnd('\\');
        int slash = path.IndexOf('\\', StringComparison.Ordinal);
        string hive = slash < 0 ? path : path[..slash];
        string rest = slash < 0 ? string.Empty : path[slash..];
        foreach ((string shortName, string longName) in Hives)
        {
            if (hive.Equals(shortName, StringComparison.OrdinalIgnoreCase) || hive.Equals(longName, StringComparison.OrdinalIgnoreCase))
            {
                return EditorRoot + "\\" + longName + rest;
            }
        }

        return null;
    }
}

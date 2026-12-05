using Niskala.Core.Models;
using Niskala.Core.Safety;
using Niskala.Guardian.Startup;

namespace Niskala.Uninstall.Startup;

public static class AppStartup
{
    public static IReadOnlyList<StartupEntry> EntriesFor(InstalledApp app, IReadOnlyList<StartupEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(entries);
        string? root = Root(app);
        string? icon = IconProgram(app.DisplayIcon);
        if (root is null && icon is null)
        {
            return [];
        }

        return [.. entries.Where(e => e.Enabled && Starts(e.TargetPath, root, icon))];
    }

    public static IReadOnlySet<string> AppsWithStartup(IReadOnlyList<InstalledApp> apps, IReadOnlyList<StartupEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(entries);
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (entries.Count == 0)
        {
            return ids;
        }

        foreach (InstalledApp app in apps)
        {
            if (EntriesFor(app, entries).Count > 0)
            {
                ids.Add(app.Id);
            }
        }

        return ids;
    }

    private static string? Root(InstalledApp app) =>
        app.InstallLocationGuard == PathVerdict.Allowed && PathSyntax.TryNormalize(app.InstallLocation, out string root) == PathVerdict.Allowed && !IsShared(root)
            ? root
            : null;

    private static bool IsShared(string root)
    {
        string[] shared =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        ];
        return shared.Any(s => s.Length > 0 && string.Equals(s.TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));
    }

    private static bool Starts(string? program, string? root, string? icon)
    {
        if (program is null || PathSyntax.TryNormalize(program, out string normalized) != PathVerdict.Allowed)
        {
            return false;
        }

        return (icon is not null && normalized.Equals(icon, StringComparison.OrdinalIgnoreCase))
            || (root is not null && PathSyntax.IsSameOrUnder(normalized, root, out _));
    }

    private static string? IconProgram(string? displayIcon)
    {
        if (string.IsNullOrWhiteSpace(displayIcon))
        {
            return null;
        }

        string text = displayIcon.Trim();
        int comma = text.LastIndexOf(',');
        if (comma > 0 && int.TryParse(text.AsSpan(comma + 1), out _))
        {
            text = text[..comma];
        }

        text = text.Trim().Trim('"');
        return text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && PathSyntax.TryNormalize(text, out string normalized) == PathVerdict.Allowed
            ? normalized
            : null;
    }
}

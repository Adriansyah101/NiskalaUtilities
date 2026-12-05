namespace Niskala.Tracker.Launching;

public static class TrackArguments
{
    public const string Switch = "--track";

    private static readonly string[] InstallerExtensions = [".exe", ".msi"];

    public static bool IsTrackLaunch(IReadOnlyList<string> args) => InstallerFrom(args) is not null;

    public static string? InstallerFrom(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            if (arg.StartsWith(Switch + "=", StringComparison.OrdinalIgnoreCase))
            {
                return Clean(arg[(Switch.Length + 1)..]);
            }

            if (arg.Equals(Switch, StringComparison.OrdinalIgnoreCase))
            {
                return i + 1 < args.Count ? Clean(args[i + 1]) : null;
            }
        }

        return null;
    }

    public static IReadOnlyList<string> Split(string? commandLine)
    {
        var parts = new List<string>();
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return parts;
        }

        var current = new System.Text.StringBuilder();
        bool quoted = false;
        bool any = false;
        foreach (char c in commandLine)
        {
            if (c == '"')
            {
                quoted = !quoted;
                any = true;
            }
            else if (char.IsWhiteSpace(c) && !quoted)
            {
                if (any)
                {
                    parts.Add(current.ToString());
                    current.Clear();
                    any = false;
                }
            }
            else
            {
                current.Append(c);
                any = true;
            }
        }

        if (any)
        {
            parts.Add(current.ToString());
        }

        return parts;
    }

    public static bool IsInstallerFile(string? path) =>
        !string.IsNullOrWhiteSpace(path) && InstallerExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    private static string? Clean(string value)
    {
        string path = value.Trim().Trim('"').Trim();
        return IsInstallerFile(path) && Path.IsPathFullyQualified(path) ? path : null;
    }
}

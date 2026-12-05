namespace Niskala.Tracker.Logs;

public static class TrackedApps
{
    public static IReadOnlySet<string> Ids(IEnumerable<InstallLog> logs)
    {
        ArgumentNullException.ThrowIfNull(logs);
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (InstallLog log in logs)
        {
            if (log.RolledBackAt is null && !string.IsNullOrWhiteSpace(log.AppId))
            {
                ids.Add(log.AppId);
            }
        }

        return ids;
    }
}

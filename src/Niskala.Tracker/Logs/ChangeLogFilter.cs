namespace Niskala.Tracker.Logs;

public enum ChangeFilter
{
    All,
    Created,
    Modified,
    Deleted,
    Registry,
}

public enum ChangeSubject
{
    File,
    Folder,
    RegistryKey,
    RegistryValue,
    FirewallRule,
}

public sealed record ChangeEntry(ChangeSubject Subject, string Path, string? ValueName, ChangeKind Change, bool RevertOnly)
{
    public bool IsRegistry => Subject is ChangeSubject.RegistryKey or ChangeSubject.RegistryValue;
}

public static class ChangeLogFilter
{
    public static IReadOnlyList<ChangeFilter> Filters { get; } = Enum.GetValues<ChangeFilter>();

    public static IReadOnlyList<ChangeEntry> Entries(InstallLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        return
        [
            .. log.Files.Select(f => new ChangeEntry(f.IsDirectory ? ChangeSubject.Folder : ChangeSubject.File, f.Path, null, f.Change, false)),
            .. log.Keys.Select(k => new ChangeEntry(ChangeSubject.RegistryKey, k.Path, null, k.Change, false)),
            .. log.Values.Select(v => new ChangeEntry(ChangeSubject.RegistryValue, v.Key, v.Name, v.Change, v.RevertOnly)),
            .. log.FirewallRules.Select(r => new ChangeEntry(ChangeSubject.FirewallRule, r.Name, null, ChangeKind.Created, false)),
        ];
    }

    public static IReadOnlyList<ChangeEntry> Apply(InstallLog log, ChangeFilter filter, string? query) => Apply(Entries(log), filter, query);

    public static IReadOnlyList<ChangeEntry> Apply(IReadOnlyList<ChangeEntry> entries, ChangeFilter filter, string? query)
    {
        ArgumentNullException.ThrowIfNull(entries);
        string text = query?.Trim() ?? string.Empty;
        return [.. entries.Where(e => Matches(e, filter) && (text.Length == 0 || Contains(e, text)))];
    }

    public static int Count(IReadOnlyList<ChangeEntry> entries, ChangeFilter filter)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return entries.Count(e => Matches(e, filter));
    }

    public static bool Matches(ChangeEntry entry, ChangeFilter filter)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return filter switch
        {
            ChangeFilter.Created => entry.Change == ChangeKind.Created,
            ChangeFilter.Modified => entry.Change == ChangeKind.Modified,
            ChangeFilter.Deleted => entry.Change == ChangeKind.Deleted,
            ChangeFilter.Registry => entry.IsRegistry,
            _ => true,
        };
    }

    private static bool Contains(ChangeEntry entry, string text) =>
        entry.Path.Contains(text, StringComparison.OrdinalIgnoreCase)
        || (entry.ValueName?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false);
}

using Niskala.Scanner.Leftovers;
using Niskala.Tracker.Recording;

namespace Niskala.Tracker.Rollback;

public sealed record MergedLeftovers(IReadOnlyList<LeftoverItem> Items, int FromLog, int FromScan);

public static class TrackedUninstall
{
    public static MergedLeftovers Merge(RollbackPlan plan, IReadOnlyList<LeftoverItem> scanned)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(scanned);
        var items = new List<LeftoverItem>(plan.Items);
        int added = 0;
        foreach (LeftoverItem item in scanned)
        {
            if (!items.Exists(existing => Covers(existing, item)))
            {
                items.Add(item);
                added++;
            }
        }

        return new MergedLeftovers(items, plan.Items.Count, added);
    }

    public static (IReadOnlyList<LeftoverItem> Logged, IReadOnlyList<LeftoverItem> Scanned) Split(RollbackPlan plan, IReadOnlyList<LeftoverItem> chosen)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(chosen);
        var logged = new List<LeftoverItem>();
        var scanned = new List<LeftoverItem>();
        foreach (LeftoverItem item in chosen)
        {
            (plan.Items.Any(p => Same(p, item)) ? logged : scanned).Add(item);
        }

        return (logged, scanned);
    }

    public static bool Covers(LeftoverItem existing, LeftoverItem candidate)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(candidate);
        if (Same(existing, candidate))
        {
            return true;
        }

        return (existing.Kind, candidate.Kind) switch
        {
            (LeftoverKind.Folder, LeftoverKind.File or LeftoverKind.Folder) => ChangeReconciler.IsSameOrUnder(candidate.Path, existing.Path),
            (LeftoverKind.RegistryKey, LeftoverKind.RegistryKey or LeftoverKind.RegistryValue) => ChangeReconciler.IsSameOrUnder(candidate.Path, existing.Path),
            _ => false,
        };
    }

    private static bool Same(LeftoverItem a, LeftoverItem b) =>
        a.Kind == b.Kind
        && string.Equals(a.Path, b.Path, StringComparison.OrdinalIgnoreCase)
        && string.Equals(a.ValueName ?? string.Empty, b.ValueName ?? string.Empty, StringComparison.OrdinalIgnoreCase);
}

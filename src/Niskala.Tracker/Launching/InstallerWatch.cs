using System.Text.RegularExpressions;
using Niskala.Core.Safety;
using Niskala.Interop.Processes;

namespace Niskala.Tracker.Launching;

public sealed record InstallerCandidate(int ProcessId, string ImagePath, DateTimeOffset SeenAt)
{
    public string Name => Path.GetFileNameWithoutExtension(ImagePath);
}

public sealed record WatchRoots(string? Downloads, string? Temp)
{
    public static WatchRoots ForCurrentUser(Func<Guid, string?> knownFolder)
    {
        ArgumentNullException.ThrowIfNull(knownFolder);
        return new WatchRoots(knownFolder(DownloadsFolder), Path.GetTempPath());
    }

    public static Guid DownloadsFolder { get; } = new("374de290-123f-4565-9164-39c4925e467b");
}

public sealed partial class InstallerWatch(WatchRoots roots, int ownProcessId)
{
    private readonly HashSet<int> _known = [];
    private readonly HashSet<int> _candidates = [];
    private bool _primed;

    public IReadOnlyList<InstallerCandidate> Next(IReadOnlyList<ProcessEntry> snapshot, Func<int, string?> imagePath, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(imagePath);
        var found = new List<InstallerCandidate>();
        var alive = new HashSet<int>(snapshot.Count);
        foreach (ProcessEntry entry in snapshot)
        {
            alive.Add(entry.Id);
            if (!_known.Add(entry.Id) || !_primed || entry.Id == ownProcessId)
            {
                continue;
            }

            if (entry.ParentId == ownProcessId || _candidates.Contains(entry.ParentId))
            {
                _candidates.Add(entry.Id);
                continue;
            }

            if (!entry.ExeName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (imagePath(entry.Id) is { } image && IsCandidate(image, roots))
            {
                _candidates.Add(entry.Id);
                found.Add(new InstallerCandidate(entry.Id, image, now));
            }
        }

        _known.IntersectWith(alive);
        _candidates.IntersectWith(alive);
        _primed = true;
        return found;
    }

    public static bool IsCandidate(string imagePath, WatchRoots roots)
    {
        ArgumentNullException.ThrowIfNull(roots);
        if (!TrackArguments.IsInstallerFile(imagePath) || PathSyntax.TryNormalize(imagePath, out string image) != PathVerdict.Allowed)
        {
            return false;
        }

        if (Under(image, roots.Downloads))
        {
            return true;
        }

        return Under(image, roots.Temp) && InstallerName().IsMatch(Path.GetFileNameWithoutExtension(image));
    }

    private static bool Under(string image, string? root) =>
        !string.IsNullOrWhiteSpace(root)
        && PathSyntax.TryNormalize(root, out string normalized) == PathVerdict.Allowed
        && PathSyntax.IsSameOrUnder(image, normalized, out _);

    [GeneratedRegex(@"setup|instal|^inst[_\-\.]|_inst$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InstallerName();
}

using Niskala.Core.Models;
using Niskala.Interop.Devices;
using Niskala.Scanner.Leftovers;

namespace Niskala.Repair.Drivers;

public sealed record DriverPaths(
    string SystemDrive,
    string ProgramFiles,
    string ProgramFilesX86,
    string ProgramData,
    string LocalAppData,
    string UsersRoot,
    string SystemProfile,
    string InfFolder)
{
    public const string LocalLowRelative = @"AppData\LocalLow";
    public const string LocalRelative = @"AppData\Local";
    public const string ServicesKey = @"HKLM\SYSTEM\CurrentControlSet\Services\";
    public const string PerMonitorScalingKey = @"HKCU\Control Panel\Desktop\PerMonitorSettings";

    private static readonly string[] SharedProfiles = ["Public", "Default", "Default User", "All Users"];

    public string LocalLow => Path.Combine(Path.GetDirectoryName(LocalAppData.TrimEnd('\\')) ?? LocalAppData, "LocalLow");

    public static DriverPaths ForCurrentMachine()
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new DriverPaths(
            Path.GetPathRoot(windows) ?? @"C:\",
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            local,
            Path.GetDirectoryName(profile) ?? profile,
            Path.Combine(windows, "System32", "config", "systemprofile"),
            Path.Combine(windows, "INF"));
    }

    public string Resolve(PathRoot root, string relative) => Path.Combine(root switch
    {
        PathRoot.SystemDrive => SystemDrive,
        PathRoot.ProgramFiles => ProgramFiles,
        PathRoot.ProgramFilesX86 => ProgramFilesX86,
        PathRoot.ProgramData => ProgramData,
        PathRoot.LocalLow => LocalLow,
        _ => LocalAppData,
    }, relative);

    public IEnumerable<string> ProfileRoots(IDriverFileSystem files, PathRoot root)
    {
        ArgumentNullException.ThrowIfNull(files);
        string relative = root == PathRoot.LocalLow ? LocalLowRelative : LocalRelative;
        foreach (string profile in files.Directories(UsersRoot))
        {
            if (!SharedProfiles.Contains(Path.GetFileName(profile), StringComparer.OrdinalIgnoreCase))
            {
                yield return Path.Combine(profile, relative);
            }
        }

        yield return Path.Combine(SystemProfile, relative);
    }
}

public interface IDriverFileSystem
{
    bool DirectoryExists(string path);

    IReadOnlyList<string> Directories(string path);

    bool KeyExists(string path);

    IReadOnlyList<string> SubKeys(string path);
}

public enum PlanNote
{
    NoAdapters,
    PciFilterNeedsRestart,
    OemExtensionsKept,
    SafeModeAdvised,
}

public sealed record PlannedPackage(DriverPackage Package, PackageRole Role, GpuVendor Vendor);

public sealed record DriverCleanPlan(CleanMode Mode, IReadOnlyList<GpuVendor> Vendors)
{
    public IReadOnlyList<DisplayAdapter> Adapters { get; init; } = [];

    public IReadOnlyList<DeviceRecord> Monitors { get; init; } = [];

    public IReadOnlyList<PlannedPackage> Packages { get; init; } = [];

    public IReadOnlyList<InstalledApp> Programs { get; init; } = [];

    public IReadOnlyList<InstalledApp> StorePackages { get; init; } = [];

    public IReadOnlyList<string> Processes { get; init; } = [];

    public IReadOnlyList<LeftoverItem> Leftovers { get; init; } = [];

    public IReadOnlyList<LeftoverItem> Caches { get; init; } = [];

    public IReadOnlyList<PlanNote> Notes { get; init; } = [];

    public bool RemovesDrivers => Mode != CleanMode.ShaderCacheOnly;

    public bool EndsWithPowerAction => Mode is CleanMode.CleanAndRestart or CleanMode.CleanAndShutdown;

    public int Count => Adapters.Count + Monitors.Count + Packages.Count + Programs.Count + StorePackages.Count + Leftovers.Count + Caches.Count;
}

public sealed record DriverCleanInput(
    CleanMode Mode,
    VendorChoice Choice,
    DriverCleanOptions Options,
    IReadOnlyList<DisplayAdapter> Adapters,
    IReadOnlyList<DeviceRecord> Monitors,
    IReadOnlyList<DriverPackage> Packages,
    IReadOnlyList<InstalledApp> Apps,
    bool IsSafeMode);

public static class DriverCleanPlanner
{
    private const int FullScore = 100;

    public static DriverCleanPlan Plan(DriverCleanInput input, DriverPaths paths, IDriverFileSystem files)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(files);
        IReadOnlyList<GpuVendor> vendors = GpuVendors.Of(input.Choice);
        DriverCleanOptions options = input.Options;
        var notes = new List<PlanNote>();
        IReadOnlyList<LeftoverItem> caches = Caches(vendors, input.Mode, options, paths, files);
        if (input.Mode == CleanMode.ShaderCacheOnly)
        {
            return new DriverCleanPlan(input.Mode, vendors) { Caches = caches };
        }

        if (!input.IsSafeMode)
        {
            notes.Add(PlanNote.SafeModeAdvised);
        }

        DisplayAdapter[] adapters = [.. input.Adapters.Where(a => vendors.Contains(a.Vendor))];
        if (adapters.Length == 0)
        {
            notes.Add(PlanNote.NoAdapters);
        }

        var packages = new List<PlannedPackage>();
        foreach (DriverPackage package in input.Packages)
        {
            foreach (GpuVendor vendor in vendors)
            {
                PackageRole role = DriverClasses.Classify(package, vendor);
                if (Include(role, vendor, input.Mode, options, notes))
                {
                    packages.Add(new PlannedPackage(package, role, vendor));
                    break;
                }
            }
        }

        var leftovers = new List<LeftoverItem>();
        var programs = new List<InstalledApp>();
        var store = new List<InstalledApp>();
        var processes = new List<string>();
        foreach (GpuVendor vendor in vendors)
        {
            VendorProfile profile = VendorProfiles.For(vendor);
            processes.AddRange(profile.Processes);
            foreach (VendorFolder folder in profile.Folders.Where(f => !VendorProfiles.Keeps(vendor, f.Owner, options)))
            {
                AddFolder(leftovers, files, paths.Resolve(folder.Root, folder.Path));
            }

            foreach (VendorKey key in profile.Keys.Where(k => !VendorProfiles.Keeps(vendor, k.Owner, options) && files.KeyExists(k.Path)))
            {
                leftovers.Add(Item(LeftoverKind.RegistryKey, key.Path));
            }

            foreach (string service in profile.Services.Where(s => files.KeyExists(DriverPaths.ServicesKey + s)))
            {
                leftovers.Add(Item(LeftoverKind.RegistryKey, DriverPaths.ServicesKey + service));
            }

            AddPrograms(input.Apps, profile.Programs.Where(p => !VendorProfiles.Keeps(vendor, p.Owner, options)), programs, leftovers);
            if (options.RemovesStorePanel(vendor))
            {
                store.AddRange(input.Apps.Where(a => IsStorePackage(a, profile.StorePackages)));
            }
        }

        if (options.RemoveVulkanRuntime)
        {
            AddPrograms(input.Apps, VendorProfiles.VulkanRuntime, programs, leftovers);
            foreach (VendorFolder folder in VendorProfiles.VulkanFolders)
            {
                AddFolder(leftovers, files, paths.Resolve(folder.Root, folder.Path));
            }
        }

        if (options.ResetDisplayScaling)
        {
            leftovers.AddRange(files.SubKeys(DriverPaths.PerMonitorScalingKey)
                .Select(k => Item(LeftoverKind.RegistryKey, $@"{DriverPaths.PerMonitorScalingKey}\{k}")));
        }

        return new DriverCleanPlan(input.Mode, vendors)
        {
            Adapters = adapters,
            Monitors = options.RemoveMonitors ? input.Monitors : [],
            Packages = packages,
            Programs = [.. programs.DistinctBy(p => p.Id)],
            StorePackages = [.. store.DistinctBy(p => p.Id)],
            Processes = [.. processes.Distinct(StringComparer.OrdinalIgnoreCase)],
            Leftovers = [.. leftovers.DistinctBy(l => (l.Kind, l.Path.ToUpperInvariant()))],
            Caches = caches,
            Notes = [.. notes.Distinct()],
        };
    }

    public static IReadOnlyList<LeftoverItem> Caches(
        IReadOnlyList<GpuVendor> vendors, CleanMode mode, DriverCleanOptions options, DriverPaths paths, IDriverFileSystem files)
    {
        ArgumentNullException.ThrowIfNull(vendors);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(files);
        IEnumerable<CacheFolder> folders = VendorProfiles.DirectXCaches.Concat(vendors
            .Where(v => mode == CleanMode.ShaderCacheOnly || options.RemovesShaderCache(v))
            .SelectMany(v => VendorProfiles.For(v).Caches));
        var items = new List<LeftoverItem>();
        foreach (CacheFolder cache in folders)
        {
            IEnumerable<string> roots = cache.Root is PathRoot.LocalAppData or PathRoot.LocalLow
                ? paths.ProfileRoots(files, cache.Root)
                : [paths.Resolve(cache.Root, string.Empty)];
            foreach (string root in roots)
            {
                foreach (string name in cache.Names)
                {
                    AddFolder(items, files, Path.Combine(root, cache.Parent, name));
                }
            }
        }

        return [.. items.DistinctBy(i => i.Path.ToUpperInvariant())];
    }

    private static bool Include(PackageRole role, GpuVendor vendor, CleanMode mode, DriverCleanOptions options, List<PlanNote> notes)
    {
        switch (role)
        {
            case PackageRole.Display or PackageRole.VendorComponent:
                return true;
            case PackageRole.OemExtension when options.RemovesOemExtensions(vendor):
                return true;
            case PackageRole.OemExtension:
                notes.Add(PlanNote.OemExtensionsKept);
                return false;
            case PackageRole.Npu:
                return options.RemovesNpu(vendor);
            case PackageRole.AudioBus:
                return options.AmdAudioBus;
            case PackageRole.PciFilter when options.AmdPciFilter && mode == CleanMode.CleanWithoutRestart:
                notes.Add(PlanNote.PciFilterNeedsRestart);
                return false;
            case PackageRole.PciFilter:
                return options.AmdPciFilter;
            default:
                return false;
        }
    }

    private static void AddPrograms(IReadOnlyList<InstalledApp> apps, IEnumerable<VendorProgram> wanted, List<InstalledApp> programs, List<LeftoverItem> leftovers)
    {
        VendorProgram[] list = [.. wanted];
        foreach (InstalledApp app in apps.Where(a => a.Package is null && a.DisplayName is { } name
            && list.Any(p => name.StartsWith(p.NameStart, StringComparison.OrdinalIgnoreCase))))
        {
            if (app.MsiProductCode is not null)
            {
                programs.Add(app);
            }
            else if (app.RegistryKey is { Length: > 0 } key)
            {
                leftovers.Add(Item(LeftoverKind.RegistryKey, key));
            }
        }
    }

    private static bool IsStorePackage(InstalledApp app, IReadOnlyList<string> names) =>
        app.Package is { } package && names.Any(n =>
            package.FamilyName.StartsWith(n + "_", StringComparison.OrdinalIgnoreCase)
            || package.FamilyName.Contains(n, StringComparison.OrdinalIgnoreCase));

    private static void AddFolder(List<LeftoverItem> items, IDriverFileSystem files, string path)
    {
        if (files.DirectoryExists(path))
        {
            items.Add(Item(LeftoverKind.Folder, path));
        }
    }

    private static LeftoverItem Item(LeftoverKind kind, string path) =>
        new(kind, path, null, FullScore, ConfidenceTier.Safe, [new LeftoverReason(LeftoverSignal.DriverComponent, FullScore, "display driver component")]);
}

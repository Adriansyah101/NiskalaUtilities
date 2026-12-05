using System.Text;

namespace Niskala.Repair.Drivers;

public enum PackageRole
{
    Unrelated,
    Display,
    VendorComponent,
    OemExtension,
    Npu,
    AudioBus,
    PciFilter,
}

public sealed record DriverPackage(string PublishedName, string Path)
{
    public string? Class { get; init; }

    public Guid? ClassGuid { get; init; }

    public string? Provider { get; init; }

    public string? Version { get; init; }

    public string? Catalog { get; init; }

    public IReadOnlyList<string> HardwareIds { get; init; } = [];

    public IReadOnlyList<string> Services { get; init; } = [];
}

public static class DriverClasses
{
    public static readonly Guid Display = new("4d36e968-e325-11ce-bfc1-08002be10318");
    public static readonly Guid Extension = new("e2f84ce7-8efa-411c-aa69-97454ca4cb57");
    public static readonly Guid SoftwareComponent = new("5c4c3332-344d-483c-8739-259e934c9cc8");
    public static readonly Guid ComputeAccelerator = new("f01a9d53-3ff6-48d2-9f97-c8a7004be10c");

    public const string AmdPciFilterService = "amdkmpfd";
    public const string AmdAudioFilterService = "amdkmafd";

    public static PackageRole Classify(DriverPackage package, GpuVendor vendor)
    {
        ArgumentNullException.ThrowIfNull(package);
        bool targets = package.HardwareIds.Any(id => GpuVendors.Targets(vendor, id));
        bool ownProvider = GpuVendors.FromProvider(package.Provider) == vendor;
        Guid? cls = package.ClassGuid;

        if (vendor == GpuVendor.Amd && ownProvider && HasService(package, AmdPciFilterService))
        {
            return PackageRole.PciFilter;
        }

        if (vendor == GpuVendor.Amd && ownProvider && HasService(package, AmdAudioFilterService))
        {
            return PackageRole.AudioBus;
        }

        if (cls == Display && targets)
        {
            return PackageRole.Display;
        }

        if (cls == Extension && targets)
        {
            return ownProvider ? PackageRole.VendorComponent : PackageRole.OemExtension;
        }

        if (cls == SoftwareComponent && targets && ownProvider)
        {
            return PackageRole.VendorComponent;
        }

        return cls == ComputeAccelerator && ownProvider && vendor is GpuVendor.Intel or GpuVendor.Qualcomm
            ? PackageRole.Npu
            : PackageRole.Unrelated;
    }

    private static bool HasService(DriverPackage package, string service) =>
        package.Services.Any(s => string.Equals(s, service, StringComparison.OrdinalIgnoreCase));
}

public static class InfReader
{
    private const string VersionSection = "Version";
    private const string StringsSection = "Strings";
    private const string ManufacturerSection = "Manufacturer";
    private const string AddServiceDirective = "AddService";

    public static DriverPackage Read(string publishedName, string path, TextReader reader)
    {
        ArgumentException.ThrowIfNullOrEmpty(publishedName);
        ArgumentNullException.ThrowIfNull(reader);
        var sections = new Dictionary<string, List<(string? Key, string Value)>>(StringComparer.OrdinalIgnoreCase);
        List<(string? Key, string Value)>? current = null;
        for (string? raw = reader.ReadLine(); raw is not null; raw = reader.ReadLine())
        {
            string line = StripComment(raw).Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line[0] == '[' && line.IndexOf(']') is > 1 and int close)
            {
                string name = line[1..close].Trim();
                if (!sections.TryGetValue(name, out current))
                {
                    current = [];
                    sections[name] = current;
                }

                continue;
            }

            if (current is null)
            {
                continue;
            }

            int equals = line.IndexOf('=');
            current.Add(equals < 0 ? (null, line) : (line[..equals].Trim(), line[(equals + 1)..].Trim()));
        }

        Dictionary<string, string> strings = Strings(sections);
        string? Version(string key) => Lookup(sections, VersionSection, key) is { } value ? Expand(value, strings) : null;

        string? driverVer = Version("DriverVer");
        return new DriverPackage(publishedName, path)
        {
            Class = Version("Class"),
            ClassGuid = Guid.TryParse(Version("ClassGuid"), out Guid guid) ? guid : null,
            Provider = Version("Provider"),
            Version = driverVer?.Split(',') is [_, var number, ..] ? number.Trim() : null,
            Catalog = Version("CatalogFile") ?? Version("CatalogFile.NTamd64"),
            HardwareIds = HardwareIds(sections),
            Services = Services(sections),
        };
    }

    public static DriverPackage? ReadFile(string path)
    {
        try
        {
            using var reader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return Read(System.IO.Path.GetFileName(path), path, reader);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string StripComment(string line)
    {
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '"')
            {
                quoted = !quoted;
            }
            else if (line[i] == ';' && !quoted)
            {
                return line[..i];
            }
        }

        return line;
    }

    private static string? Lookup(Dictionary<string, List<(string? Key, string Value)>> sections, string section, string key) =>
        sections.TryGetValue(section, out List<(string? Key, string Value)>? lines)
            ? lines.FirstOrDefault(l => string.Equals(l.Key, key, StringComparison.OrdinalIgnoreCase)).Value
            : null;

    private static Dictionary<string, string> Strings(Dictionary<string, List<(string? Key, string Value)>> sections)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (sections.TryGetValue(StringsSection, out List<(string? Key, string Value)>? lines))
        {
            foreach ((string? key, string value) in lines)
            {
                if (key is not null)
                {
                    map[key] = Unquote(value);
                }
            }
        }

        return map;
    }

    private static string Expand(string value, Dictionary<string, string> strings)
    {
        string text = Unquote(value);
        if (text.Length > 2 && text[0] == '%' && text[^1] == '%' && strings.TryGetValue(text[1..^1], out string? expanded))
        {
            return expanded;
        }

        return text;
    }

    private static string Unquote(string value) => value.Length >= 2 && value[0] == '"' && value[^1] == '"' ? value[1..^1] : value;

    private static string[] HardwareIds(Dictionary<string, List<(string? Key, string Value)>> sections)
    {
        if (!sections.TryGetValue(ManufacturerSection, out List<(string? Key, string Value)>? manufacturers))
        {
            return [];
        }

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach ((_, string value) in manufacturers)
        {
            string[] parts = [.. value.Split(',').Select(p => p.Trim()).Where(p => p.Length > 0)];
            if (parts.Length == 0)
            {
                continue;
            }

            IEnumerable<string> models = parts.Length == 1 ? [parts[0]] : [parts[0], .. parts.Skip(1).Select(d => $"{parts[0]}.{d}")];
            foreach (string model in models)
            {
                if (!sections.TryGetValue(model, out List<(string? Key, string Value)>? entries))
                {
                    continue;
                }

                foreach ((string? key, string entry) in entries)
                {
                    if (key is null)
                    {
                        continue;
                    }

                    foreach (string id in entry.Split(',').Skip(1).Select(i => i.Trim()).Where(i => i.Length > 0))
                    {
                        ids.Add(id);
                    }
                }
            }
        }

        return [.. ids];
    }

    private static string[] Services(Dictionary<string, List<(string? Key, string Value)>> sections) =>
        [.. sections.Values.SelectMany(l => l)
            .Where(l => string.Equals(l.Key, AddServiceDirective, StringComparison.OrdinalIgnoreCase))
            .Select(l => Unquote(l.Value.Split(',')[0].Trim()))
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
}

public static class DriverStoreCatalog
{
    public const string PublishedPattern = "oem*.inf";

    public static IReadOnlyList<DriverPackage> Read(string infFolder)
    {
        ArgumentException.ThrowIfNullOrEmpty(infFolder);
        if (!Directory.Exists(infFolder))
        {
            return [];
        }

        return [.. Directory.EnumerateFiles(infFolder, PublishedPattern)
            .Select(InfReader.ReadFile)
            .OfType<DriverPackage>()
            .OrderBy(p => p.PublishedName, StringComparer.OrdinalIgnoreCase)];
    }
}

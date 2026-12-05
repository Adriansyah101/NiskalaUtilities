namespace Niskala.Repair.Drivers;

public enum GpuVendor
{
    Unknown,
    Nvidia,
    Amd,
    Intel,
    Qualcomm,
}

public enum VendorChoice
{
    Nvidia,
    Amd,
    Intel,
    Qualcomm,
    All,
}

public static class GpuVendors
{
    public const string AmdChipsetId = "VEN_1022";

    private static readonly (GpuVendor Vendor, string[] Ids, string[] Providers)[] Table =
    [
        (GpuVendor.Nvidia, ["VEN_10DE"], ["NVIDIA"]),
        (GpuVendor.Amd, ["VEN_1002"], ["Advanced Micro Devices", "AMD", "ATI Technologies"]),
        (GpuVendor.Intel, ["VEN_8086"], ["Intel"]),
        (GpuVendor.Qualcomm, ["VEN_QCOM", "VEN_5143"], ["Qualcomm"]),
    ];

    public static IReadOnlyList<GpuVendor> Known { get; } = [GpuVendor.Nvidia, GpuVendor.Amd, GpuVendor.Intel, GpuVendor.Qualcomm];

    public static IReadOnlyList<VendorChoice> Choices { get; } = [VendorChoice.Nvidia, VendorChoice.Amd, VendorChoice.Intel, VendorChoice.Qualcomm, VendorChoice.All];

    public static GpuVendor FromHardwareIds(IEnumerable<string> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        foreach (string id in ids)
        {
            foreach ((GpuVendor vendor, string[] tokens, _) in Table)
            {
                if (tokens.Any(t => HasToken(id, t)))
                {
                    return vendor;
                }
            }
        }

        return GpuVendor.Unknown;
    }

    public static GpuVendor FromProvider(string? provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
        {
            return GpuVendor.Unknown;
        }

        foreach ((GpuVendor vendor, _, string[] names) in Table)
        {
            if (names.Any(n => provider.StartsWith(n, StringComparison.OrdinalIgnoreCase)))
            {
                return vendor;
            }
        }

        return GpuVendor.Unknown;
    }

    public static bool Targets(GpuVendor vendor, string hardwareId) =>
        Table.Any(t => t.Vendor == vendor && t.Ids.Any(id => HasToken(hardwareId, id)));

    public static IReadOnlyList<GpuVendor> Of(VendorChoice choice) => choice switch
    {
        VendorChoice.Nvidia => [GpuVendor.Nvidia],
        VendorChoice.Amd => [GpuVendor.Amd],
        VendorChoice.Intel => [GpuVendor.Intel],
        VendorChoice.Qualcomm => [GpuVendor.Qualcomm],
        _ => Known,
    };

    public static VendorChoice ChoiceFor(GpuVendor vendor) => vendor switch
    {
        GpuVendor.Nvidia => VendorChoice.Nvidia,
        GpuVendor.Amd => VendorChoice.Amd,
        GpuVendor.Intel => VendorChoice.Intel,
        GpuVendor.Qualcomm => VendorChoice.Qualcomm,
        _ => VendorChoice.All,
    };

    public static VendorChoice Preferred(IReadOnlyList<DisplayAdapter> adapters, VendorChoice? remembered)
    {
        ArgumentNullException.ThrowIfNull(adapters);
        if (remembered is { } choice && (choice == VendorChoice.All || adapters.Any(a => ChoiceFor(a.Vendor) == choice)))
        {
            return choice;
        }

        DisplayAdapter? active = adapters.FirstOrDefault(a => a.Vendor != GpuVendor.Unknown && a.HasDriver)
            ?? adapters.FirstOrDefault(a => a.Vendor != GpuVendor.Unknown);
        return active is null ? VendorChoice.All : ChoiceFor(active.Vendor);
    }

    private static bool HasToken(string id, string token)
    {
        int at = id.IndexOf(token, StringComparison.OrdinalIgnoreCase);
        if (at < 0)
        {
            return false;
        }

        int end = at + token.Length;
        bool startOk = at == 0 || id[at - 1] is '\\' or '&' or '#';
        bool endOk = end == id.Length || id[end] is '&' or '\\' or '#';
        return startOk && endOk;
    }
}

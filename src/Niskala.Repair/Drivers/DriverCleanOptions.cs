using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Niskala.Repair.Drivers;

public enum CleanMode
{
    CleanAndRestart,
    CleanWithoutRestart,
    CleanAndShutdown,
    ShaderCacheOnly,
}

public sealed record DriverCleanOptions
{
    public bool RemoveMonitors { get; init; } = true;

    public bool ResetDisplayScaling { get; init; }

    public bool CreateRestorePoint { get; init; } = true;

    public bool RemoveVulkanRuntime { get; init; } = true;

    public bool RememberLastGpu { get; init; }

    public bool SafeModePrompt { get; init; } = true;

    public bool NvidiaInstallerFolder { get; init; } = true;

    public bool NvidiaPhysX { get; init; } = true;

    public bool Nvidia3DTvPlay { get; init; } = true;

    public bool NvidiaApp { get; init; } = true;

    public bool NvidiaBroadcast { get; init; } = true;

    public bool NvidiaStorePanel { get; init; } = true;

    public bool NvidiaShaderCache { get; init; } = true;

    public bool KeepNvidiaProfiles { get; init; }

    public bool AmdInstallerFolder { get; init; } = true;

    public bool AmdPciFilter { get; init; } = true;

    public bool AmdAudioBus { get; init; } = true;

    public bool AmdShaderCache { get; init; } = true;

    public bool AmdStorePanel { get; init; } = true;

    public bool IntelStorePanel { get; init; } = true;

    public bool IntelGraphicsSoftware { get; init; } = true;

    public bool IntelLevelZero { get; init; } = true;

    public bool IntelEnduranceGaming { get; init; } = true;

    public bool IntelNpu { get; init; } = true;

    public bool IntelOemExtensions { get; init; }

    public bool QualcommStorePanel { get; init; } = true;

    public bool QualcommNpu { get; init; } = true;

    public bool QualcommOemExtensions { get; init; }

    public VendorChoice? LastChoice { get; init; }

    public static DriverCleanOptions Recommended { get; } = new();

    public DriverCleanOptions Reset() => Recommended with { LastChoice = LastChoice };

    public bool RemovesOemExtensions(GpuVendor vendor) => vendor switch
    {
        GpuVendor.Intel => IntelOemExtensions,
        GpuVendor.Qualcomm => QualcommOemExtensions,
        _ => false,
    };

    public bool RemovesNpu(GpuVendor vendor) => vendor switch
    {
        GpuVendor.Intel => IntelNpu,
        GpuVendor.Qualcomm => QualcommNpu,
        _ => false,
    };

    public bool RemovesStorePanel(GpuVendor vendor) => vendor switch
    {
        GpuVendor.Nvidia => NvidiaStorePanel,
        GpuVendor.Amd => AmdStorePanel,
        GpuVendor.Intel => IntelStorePanel,
        GpuVendor.Qualcomm => QualcommStorePanel,
        _ => false,
    };

    public bool RemovesShaderCache(GpuVendor vendor) => vendor switch
    {
        GpuVendor.Nvidia => NvidiaShaderCache,
        GpuVendor.Amd => AmdShaderCache,
        _ => true,
    };
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    WriteIndented = true)]
[JsonSerializable(typeof(DriverCleanOptions))]
internal sealed partial class DriverOptionsJsonContext : JsonSerializerContext;

public sealed class DriverOptionsStore(string path, ILogger? logger = null)
{
    private readonly ILogger _logger = logger ?? NullLogger.Instance;

    public const string FileName = "display-driver-options.json";

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Niskala", FileName);

    public DriverCleanOptions Load()
    {
        try
        {
            if (!File.Exists(path))
            {
                return DriverCleanOptions.Recommended;
            }

            using FileStream stream = File.OpenRead(path);
            return JsonSerializer.Deserialize(stream, DriverOptionsJsonContext.Default.DriverCleanOptions) ?? DriverCleanOptions.Recommended;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            DriverLog.OptionsFailed(_logger, path, ex.Message);
            return DriverCleanOptions.Recommended;
        }
    }

    public void Save(DriverCleanOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temporary = path + ".tmp";
            using (FileStream stream = File.Create(temporary))
            {
                JsonSerializer.Serialize(stream, options, DriverOptionsJsonContext.Default.DriverCleanOptions);
            }

            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DriverLog.OptionsFailed(_logger, path, ex.Message);
        }
    }
}

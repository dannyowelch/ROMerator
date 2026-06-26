using System.Text.Json;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Options;

public sealed class GlobalOptionsService(IGlobalOptionsRepository repository)
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public GlobalOptions GetOptions()
    {
        var json = repository.GetOptionsJson();
        if (string.IsNullOrWhiteSpace(json))
        {
            return new GlobalOptions();
        }

        try
        {
            return JsonSerializer.Deserialize<GlobalOptions>(json, SerializerOptions) ?? new GlobalOptions();
        }
        catch (JsonException)
        {
            return new GlobalOptions();
        }
    }

    public void SaveOptions(GlobalOptions options)
    {
        var normalized = Normalize(options);
        var json = JsonSerializer.Serialize(normalized, SerializerOptions);
        repository.SaveOptionsJson(json);
    }

    public static GlobalOptions Normalize(GlobalOptions options)
    {
        var threshold = options.LargeFileHashThresholdBytes;
        if (threshold <= 0)
        {
            threshold = GlobalOptions.DefaultLargeFileHashThresholdBytes;
        }

        return new GlobalOptions
        {
            SkipHashForLargeFiles = options.SkipHashForLargeFiles,
            LargeFileHashThresholdBytes = threshold,
            SkipHashForExtensions = options.SkipHashForExtensions,
            SkipHashExtensions = string.IsNullOrWhiteSpace(options.SkipHashExtensions)
                ? GlobalOptions.DefaultSkipHashExtensions
                : SkipHashExtensionsParser.NormalizeList(options.SkipHashExtensions),
            SkipHashForArchiveContainers = options.SkipHashForArchiveContainers,
            ScanParallelism = NormalizeScanParallelism(options.ScanParallelism),
            UseSystemInfoScanExtensions = options.UseSystemInfoScanExtensions
        };
    }

    private static int NormalizeScanParallelism(int scanParallelism)
    {
        if (scanParallelism <= 0)
        {
            return GlobalOptions.DefaultScanParallelism;
        }

        return Math.Min(scanParallelism, GlobalOptions.MaxScanParallelism);
    }
}

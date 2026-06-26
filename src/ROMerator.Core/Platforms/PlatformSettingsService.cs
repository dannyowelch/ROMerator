using System.Text.Json;
using ROMerator.Core.Options;
using ROMerator.Core.Scanning;
using ROMerator.Data.Entities;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Platforms;

public static class PlatformSettingsService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public static PlatformSettings GetSettings(Platform? platform)
    {
        if (platform is null || string.IsNullOrWhiteSpace(platform.SettingsJson))
        {
            return new PlatformSettings();
        }

        try
        {
            return JsonSerializer.Deserialize<PlatformSettings>(platform.SettingsJson, SerializerOptions)
                ?? new PlatformSettings();
        }
        catch (JsonException)
        {
            return new PlatformSettings();
        }
    }

    public static bool HasCustomScanExtensions(Platform? platform)
    {
        var settings = GetSettings(platform);
        return settings.ScanExtensions is { Count: > 0 };
    }

    public static IReadOnlyList<string> GetEffectiveScanExtensions(
        Platform? platform,
        IReadOnlyList<string>? systemInfoFilePaths = null)
    {
        var settings = GetSettings(platform);
        if (settings.ScanExtensions is { Count: > 0 })
        {
            return NormalizeExtensions(settings.ScanExtensions);
        }

        if (systemInfoFilePaths is not null)
        {
            foreach (var path in systemInfoFilePaths)
            {
                if (SystemInfoParser.TryReadExtensions(path, out var extensions))
                {
                    return NormalizeExtensions(extensions);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(platform?.Slug))
        {
            return EsDeSystemCatalog.GetScanExtensions(platform.Slug);
        }

        return RomExtensionFilter.DefaultRomExtensionNames;
    }

    public static IReadOnlyList<string> GetDefaultScanExtensions(
        string? platformSlug,
        IReadOnlyList<string>? systemInfoFilePaths = null)
    {
        if (systemInfoFilePaths is not null)
        {
            foreach (var path in systemInfoFilePaths)
            {
                if (SystemInfoParser.TryReadExtensions(path, out var extensions))
                {
                    return NormalizeExtensions(extensions);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(platformSlug))
        {
            return EsDeSystemCatalog.GetScanExtensions(platformSlug);
        }

        return RomExtensionFilter.DefaultRomExtensionNames;
    }

    public static RomExtensionFilter CreateFilter(
        Platform? platform,
        IReadOnlyList<string>? systemInfoFilePaths = null) =>
        new(GetEffectiveScanExtensions(platform, systemInfoFilePaths));

    public static string SerializeSettings(PlatformSettings settings)
    {
        var normalized = new PlatformSettings
        {
            ScanExtensions = settings.ScanExtensions is null
                ? null
                : NormalizeExtensions(settings.ScanExtensions).ToList()
        };

        return JsonSerializer.Serialize(normalized, SerializerOptions);
    }

    public static IReadOnlyList<string> NormalizeExtensions(IEnumerable<string> extensions)
    {
        var normalized = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var extension in extensions)
        {
            var value = SkipHashExtensionsParser.NormalizeExtension(extension);
            if (string.IsNullOrEmpty(value) || value is "zip" or "7z" || !seen.Add(value))
            {
                continue;
            }

            normalized.Add(value);
        }

        return normalized.OrderBy(extension => extension, StringComparer.OrdinalIgnoreCase).ToList();
    }
}

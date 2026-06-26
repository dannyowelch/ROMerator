using System.Reflection;
using System.Text.Json;

namespace ROMerator.Data.Seeding;

public sealed record EsDeSystemDefinition(string Slug, string Name, IReadOnlyList<string> ScanExtensions);

public static class EsDeSystemCatalog
{
    private static readonly Lazy<IReadOnlyList<EsDeSystemDefinition>> SystemsLazy = new(LoadSystems);
    private static readonly Lazy<IReadOnlyList<DefaultPlatform>> DefaultPlatformsLazy = new(() =>
        SystemsLazy.Value
            .Select(system => new DefaultPlatform(system.Name, system.Slug))
            .ToList());
    private static readonly Lazy<IReadOnlyDictionary<string, EsDeSystemDefinition>> SystemsBySlugLazy = new(() =>
        SystemsLazy.Value.ToDictionary(system => system.Slug, StringComparer.OrdinalIgnoreCase));
    private static readonly Lazy<IReadOnlyList<string>> FallbackScanExtensionsLazy = new(() =>
        SystemsLazy.Value
            .SelectMany(system => system.ScanExtensions)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(extension => extension, StringComparer.OrdinalIgnoreCase)
            .ToList());

    public static IReadOnlyList<DefaultPlatform> AllPlatforms => DefaultPlatformsLazy.Value;

    public static IReadOnlyList<string> FallbackScanExtensions => FallbackScanExtensionsLazy.Value;

    public static IReadOnlyList<string> GetScanExtensions(string slug)
    {
        if (SystemsBySlugLazy.Value.TryGetValue(slug, out var system))
        {
            return system.ScanExtensions;
        }

        return FallbackScanExtensions;
    }

    public static bool TryGetSystem(string slug, out EsDeSystemDefinition system) =>
        SystemsBySlugLazy.Value.TryGetValue(slug, out system!);

    private static IReadOnlyList<EsDeSystemDefinition> LoadSystems()
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("ROMerator.Data.Seeding.esde_systems.json")
            ?? throw new InvalidOperationException("Embedded ES-DE system catalog was not found.");

        var entries = JsonSerializer.Deserialize<List<EsDeSystemCatalogEntry>>(
            stream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Embedded ES-DE system catalog could not be parsed.");

        return entries
            .Select(entry => new EsDeSystemDefinition(
                entry.Slug,
                entry.Name,
                NormalizeExtensions(entry.ScanExtensions)))
            .OrderBy(system => system.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IReadOnlyList<string> NormalizeExtensions(IEnumerable<string>? extensions)
    {
        if (extensions is null)
        {
            return [];
        }

        var normalized = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var extension in extensions)
        {
            if (string.IsNullOrWhiteSpace(extension))
            {
                continue;
            }

            var value = extension.Trim().TrimStart('.').ToLowerInvariant();
            if (value.Length == 0 || !seen.Add(value))
            {
                continue;
            }

            if (value is "zip" or "7z")
            {
                continue;
            }

            normalized.Add(value);
        }

        return normalized.OrderBy(extension => extension, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private sealed class EsDeSystemCatalogEntry
    {
        public string Slug { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public List<string>? ScanExtensions { get; set; }
    }
}

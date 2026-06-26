namespace ROMerator.Data.Seeding;

public readonly record struct DefaultPlatform(string Name, string EsDeFolderName);

public static class DefaultPlatforms
{
    /// <summary>
    /// Default platforms with ES-DE ROM folder names as slugs.
    /// Sourced from ES-DE es_systems.xml via the embedded esde_systems.json catalog.
    /// </summary>
    public static IReadOnlyList<DefaultPlatform> Platforms => EsDeSystemCatalog.AllPlatforms;
}

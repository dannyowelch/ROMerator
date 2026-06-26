using ROMerator.Core.Scanning;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

public class EsDeSystemCatalogTests
{
    [Fact]
    public void Catalog_contains_commodore_64_extensions()
    {
        Assert.True(EsDeSystemCatalog.TryGetSystem("c64", out var system));
        Assert.Equal("Commodore 64", system.Name);
        Assert.Contains("d64", system.ScanExtensions);
        Assert.Contains("t64", system.ScanExtensions);
        Assert.Contains("crt", system.ScanExtensions);
        Assert.Contains("prg", system.ScanExtensions);
    }

    [Fact]
    public void Catalog_contains_xbox_360_extensions()
    {
        Assert.True(EsDeSystemCatalog.TryGetSystem("xbox360", out var system));
        Assert.Equal("Microsoft Xbox 360", system.Name);
        Assert.Contains("iso", system.ScanExtensions);
        Assert.Contains("zar", system.ScanExtensions);
        Assert.Contains("xex", system.ScanExtensions);
        Assert.Contains("lnk", system.ScanExtensions);
    }

    [Fact]
    public void DefaultPlatforms_matches_catalog_count()
    {
        Assert.Equal(EsDeSystemCatalog.AllPlatforms.Count, DefaultPlatforms.Platforms.Count);
    }

    [Fact]
    public void DefaultPlatforms_includes_existing_curated_systems()
    {
        Assert.Contains(DefaultPlatforms.Platforms, platform => platform.EsDeFolderName == "gc");
        Assert.Contains(DefaultPlatforms.Platforms, platform => platform.EsDeFolderName == "c64");
        Assert.Contains(DefaultPlatforms.Platforms, platform => platform.EsDeFolderName == "nes");
    }
}

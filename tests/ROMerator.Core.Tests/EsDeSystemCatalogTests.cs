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
    public void Catalog_contains_xbox_extensions()
    {
        Assert.True(EsDeSystemCatalog.TryGetSystem("xbox", out var system));
        Assert.Equal("Microsoft Xbox", system.Name);
        Assert.Contains("iso", system.ScanExtensions);
        Assert.Contains("xiso", system.ScanExtensions);
    }

    [Fact]
    public void Catalog_contains_xbox_360_extensions()
    {
        Assert.True(EsDeSystemCatalog.TryGetSystem("xbox360", out var system));
        Assert.Equal("Microsoft Xbox 360", system.Name);
        Assert.Contains("iso", system.ScanExtensions);
        Assert.Contains("zar", system.ScanExtensions);
    }

    [Fact]
    public void Catalog_contains_atari_lynx_extensions()
    {
        Assert.True(EsDeSystemCatalog.TryGetSystem("atarilynx", out var system));
        Assert.Equal("Atari Lynx", system.Name);
        Assert.Contains("lnx", system.ScanExtensions);
        Assert.Contains("lyx", system.ScanExtensions);
        Assert.Contains("o", system.ScanExtensions);
    }

    [Fact]
    public void Catalog_contains_sega_game_gear_extensions()
    {
        Assert.True(EsDeSystemCatalog.TryGetSystem("gamegear", out var system));
        Assert.Equal("Sega Game Gear", system.Name);
        Assert.Contains("gg", system.ScanExtensions);
        Assert.Contains("sms", system.ScanExtensions);
    }

    [Fact]
    public void Catalog_contains_gce_vectrex_extensions()
    {
        Assert.True(EsDeSystemCatalog.TryGetSystem("vectrex", out var system));
        Assert.Equal("GCE Vectrex", system.Name);
        Assert.Contains("vec", system.ScanExtensions);
        Assert.Contains("bin", system.ScanExtensions);
        Assert.Contains("gam", system.ScanExtensions);
        Assert.Contains("vc", system.ScanExtensions);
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

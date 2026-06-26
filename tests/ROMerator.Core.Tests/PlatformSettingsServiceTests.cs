using ROMerator.Core.Platforms;
using ROMerator.Core.Scanning;
using ROMerator.Data.Entities;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

public class PlatformSettingsServiceTests
{
    [Fact]
    public void GetEffectiveScanExtensions_uses_catalog_defaults_for_known_slug()
    {
        var platform = new Platform
        {
            Id = 1,
            Name = "Commodore 64",
            Slug = "c64"
        };

        var extensions = PlatformSettingsService.GetEffectiveScanExtensions(platform);

        Assert.Contains("d64", extensions);
        Assert.Contains("t64", extensions);
        Assert.Contains("crt", extensions);
        Assert.Contains("prg", extensions);
    }

    [Fact]
    public void GetEffectiveScanExtensions_uses_platform_settings_when_present()
    {
        var platform = new Platform
        {
            Id = 1,
            Name = "GameCube",
            Slug = "gc",
            SettingsJson = PlatformSettingsService.SerializeSettings(new PlatformSettings
            {
                ScanExtensions = ["rvz", "m3u", "iso"]
            })
        };

        var extensions = PlatformSettingsService.GetEffectiveScanExtensions(platform);

        Assert.Equal(["iso", "m3u", "rvz"], extensions);
    }

    [Fact]
    public void GetEffectiveScanExtensions_prefers_systeminfo_over_catalog()
    {
        var platform = new Platform
        {
            Id = 1,
            Name = "Commodore 64",
            Slug = "c64"
        };

        const string content = """
            System name:
            c64

            Full system name:
            Commodore 64

            Supported file extensions:
            .d64 .D64 .t64 .T64 .prg .PRG
            """;

        var extensions = PlatformSettingsService.GetEffectiveScanExtensions(
            platform,
            systemInfoFilePaths: [WriteTempSystemInfo(content)]);

        Assert.Equal(["d64", "prg", "t64"], extensions);
    }

    [Fact]
    public void CreateFilter_honors_platform_specific_extensions()
    {
        var platform = new Platform
        {
            Id = 1,
            Name = "GameCube",
            Slug = "gc",
            SettingsJson = PlatformSettingsService.SerializeSettings(new PlatformSettings
            {
                ScanExtensions = ["rvz", "m3u"]
            })
        };

        var filter = PlatformSettingsService.CreateFilter(platform);

        Assert.True(filter.ShouldScanFile("game.rvz"));
        Assert.False(filter.ShouldScanFile("game.iso"));
    }

    [Fact]
    public void GetDefaultScanExtensions_uses_gamecube_catalog_defaults()
    {
        var extensions = PlatformSettingsService.GetDefaultScanExtensions("gc");

        Assert.Contains("rvz", extensions);
        Assert.Contains("gcm", extensions);
    }

    private static string WriteTempSystemInfo(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"systeminfo-{Guid.NewGuid():N}.txt");
        File.WriteAllText(path, content);
        return path;
    }
}

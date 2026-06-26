using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

public class DefaultPlatformsTests
{
    [Theory]
    [InlineData("Nintendo Entertainment System", "nes")]
    [InlineData("NEC TurboGrafx-CD", "tg-cd")]
    [InlineData("Philips CD-i", "cdimono1")]
    [InlineData("Nintendo 3DS", "n3ds")]
    [InlineData("Sega Genesis", "genesis")]
    public void Platforms_use_es_de_folder_names(string name, string expectedSlug)
    {
        var platform = DefaultPlatforms.Platforms.Single(platform => platform.Name == name);
        Assert.Equal(expectedSlug, platform.EsDeFolderName);
    }

    [Fact]
    public void Platforms_have_unique_es_de_folder_names()
    {
        var slugs = DefaultPlatforms.Platforms.Select(platform => platform.EsDeFolderName).ToList();
        Assert.Equal(slugs.Count, slugs.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }
}

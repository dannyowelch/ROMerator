using ROMerator.Core.ScanLocations;
using ROMerator.Data.Entities;

namespace ROMerator.Core.Tests;

public class PlatformFolderMatcherTests
{
    [Theory]
    [InlineData("nes", "Nintendo NES", "nes")]
    [InlineData("atari2600", "Atari 2600", "atari2600")]
    [InlineData("genesis", "Sega Genesis", "genesis")]
    [InlineData("megadrive", "Sega Genesis", "genesis")]
    [InlineData("psx", "Sony Playstation", "psx")]
    [InlineData("playstation", "Sony Playstation", "psx")]
    public void Match_maps_esde_and_alias_folder_names(
        string folderName,
        string platformName,
        string expectedSlug)
    {
        var platforms = CreatePlatforms((platformName, expectedSlug));

        var match = PlatformFolderMatcher.Match(folderName, platforms);

        Assert.NotNull(match);
        Assert.Equal(expectedSlug, match.Platform.Slug);
    }

    [Theory]
    [InlineData("Nintendo 64", "Nintendo 64", "n64")]
    [InlineData("Commodore 64", "Commodore 64", "c64")]
    [InlineData("Commodore Amiga", "Commodore Amiga", "amiga")]
    [InlineData("Microsoft XBOX", "Microsoft XBOX", "xbox")]
    [InlineData("Microsoft XBOX 360", "Microsoft XBOX 360", "xbox360")]
    [InlineData("MS-DOS", "MS-DOS", "dos")]
    [InlineData("Nintendo NES", "Nintendo NES", "nes")]
    [InlineData("Nintendo Game Boy", "Nintendo Game Boy", "gb")]
    [InlineData("Nintendo GameCube", "Nintendo GameCube", "gc")]
    [InlineData("Nintendo Wii", "Nintendo Wii", "wii")]
    [InlineData("Sega Genesis", "Sega Genesis", "genesis")]
    public void Match_maps_launchbox_style_folder_names(
        string folderName,
        string platformName,
        string expectedSlug)
    {
        var platforms = CreatePlatforms((platformName, expectedSlug));

        var match = PlatformFolderMatcher.Match(folderName, platforms);

        Assert.NotNull(match);
        Assert.Equal(expectedSlug, match.Platform.Slug);
    }

    [Fact]
    public void Match_maps_3do_launchbox_folder_name()
    {
        var platforms = CreatePlatforms(("Panasonic 3DO", "3do"));

        var match = PlatformFolderMatcher.Match("3DO Interactive Multiplayer", platforms);

        Assert.NotNull(match);
        Assert.Equal("3do", match.Platform.Slug);
    }

    [Fact]
    public void Match_returns_null_for_unknown_folder()
    {
        var platforms = CreatePlatforms(("Nintendo NES", "nes"));

        Assert.Null(PlatformFolderMatcher.Match("unknown-platform", platforms));
    }

    private static IReadOnlyList<Platform> CreatePlatforms(params (string Name, string Slug)[] platforms) =>
        platforms.Select((platform, index) => new Platform
        {
            Id = index + 1,
            Name = platform.Name,
            Slug = platform.Slug
        }).ToList();
}

using ROMerator.Core.Scanning;

namespace ROMerator.Core.Tests;

public class RomExtensionFilterTests
{
    [Theory]
    [InlineData("game.nes", true)]
    [InlineData("game.zip", true)]
    [InlineData("game.7z", true)]
    [InlineData("readme.txt", false)]
    [InlineData(".hidden", false)]
    public void ShouldScanFile_matches_expected_extensions(string fileName, bool expected)
    {
        Assert.Equal(expected, RomExtensionFilter.ShouldScanFile(fileName));
    }

    [Fact]
    public void ShouldScanArchiveEntry_ignores_macosx_paths()
    {
        Assert.False(RomExtensionFilter.ShouldScanArchiveEntry("__MACOSX/game.nes"));
        Assert.True(RomExtensionFilter.ShouldScanArchiveEntry("game.nes"));
    }
}

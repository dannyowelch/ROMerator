using ROMerator.Core.Scanning;

namespace ROMerator.Core.Tests;

public class RomExtensionFilterTests
{
    [Theory]
    [InlineData("game.nes", true)]
    [InlineData("game.rvz", true)]
    [InlineData("game.zip", true)]
    [InlineData("game.7z", true)]
    [InlineData("readme.txt", false)]
    [InlineData(".hidden", false)]
    public void ShouldScanFile_matches_expected_extensions(string fileName, bool expected)
    {
        Assert.Equal(expected, RomExtensionFilter.Default.ShouldScanFile(fileName));
    }

    [Fact]
    public void ShouldScanArchiveEntry_ignores_macosx_paths()
    {
        Assert.False(RomExtensionFilter.Default.ShouldScanArchiveEntry("__MACOSX/game.nes"));
        Assert.True(RomExtensionFilter.Default.ShouldScanArchiveEntry("game.nes"));
    }

    [Fact]
    public void CustomFilter_limits_loose_files_to_configured_extensions()
    {
        var filter = new RomExtensionFilter(["rvz", "m3u"]);

        Assert.True(filter.ShouldScanFile("game.rvz"));
        Assert.True(filter.ShouldScanFile("playlist.m3u"));
        Assert.False(filter.ShouldScanFile("game.iso"));
        Assert.True(filter.ShouldScanFile("archive.zip"));
    }

    [Fact]
    public void CustomFilter_limits_archive_entries_to_configured_extensions()
    {
        var filter = new RomExtensionFilter(["nes"]);

        Assert.True(filter.ShouldScanArchiveEntry("game.nes"));
        Assert.False(filter.ShouldScanArchiveEntry("game.smc"));
    }
}

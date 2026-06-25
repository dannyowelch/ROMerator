using ROMerator.Core.Scanning;

namespace ROMerator.Core.Tests;

public class CueSheetParserTests
{
    [Fact]
    public void ParseReferencedFiles_reads_quoted_and_unquoted_file_lines()
    {
        const string cue = """
            FILE "disc.bin" BINARY
              TRACK 01 MODE2/2352
                INDEX 01 00:00:00
            FILE disc.iso BINARY
              TRACK 02 AUDIO
                INDEX 01 00:00:00
            """;

        var referenced = CueSheetParser.ParseReferencedFiles(cue);

        Assert.Equal(2, referenced.Count);
        Assert.Contains("disc.bin", referenced);
        Assert.Contains("disc.iso", referenced);
    }

    [Fact]
    public void ResolveCompanionPath_resolves_relative_to_cue_directory()
    {
        var cuePath = @"D:\Roms\Game Title\game.cue";
        var companionPath = CueSheetParser.ResolveCompanionPath(cuePath, "disc.bin");

        Assert.Equal(
            Path.GetFullPath(@"D:\Roms\Game Title\disc.bin"),
            companionPath);
    }

    [Fact]
    public void ResolveArchiveCompanionPath_resolves_relative_to_inner_cue_directory()
    {
        var companionPath = CueSheetParser.ResolveArchiveCompanionPath(
            "Game Title/game.cue",
            "disc.iso");

        Assert.Equal("Game Title/disc.iso", companionPath);
    }
}

using ROMerator.Core.Scanning;
using ROMerator.Data.Enums;

namespace ROMerator.Core.Tests;

public class M3uPlaylistParserTests
{
    [Fact]
    public void ParseReferencedFiles_skips_comments_and_blank_lines()
    {
        const string m3u = """
            #EXTM3U
            Grandia II (USA) (Disc 1).chd
            #EXTINF:123,Grandia II (USA) (Disc 2)
            Grandia II (USA) (Disc 2).chd

            """;

        var referenced = M3uPlaylistParser.ParseReferencedFiles(m3u);

        Assert.Equal(2, referenced.Count);
        Assert.Equal("Grandia II (USA) (Disc 1).chd", referenced[0]);
        Assert.Equal("Grandia II (USA) (Disc 2).chd", referenced[1]);
    }

    [Fact]
    public void ResolveCompanionPath_resolves_relative_to_m3u_directory()
    {
        var m3uPath = @"E:\LaunchBox\Games\Sega Dreamcast\Grandia II (USA).m3u";
        var companionPath = M3uPlaylistParser.ResolveCompanionPath(
            m3uPath,
            @".m3u_discs\Grandia II (USA) (Disc 1).chd");

        Assert.Equal(
            Path.GetFullPath(@"E:\LaunchBox\Games\Sega Dreamcast\.m3u_discs\Grandia II (USA) (Disc 1).chd"),
            companionPath);
    }
}

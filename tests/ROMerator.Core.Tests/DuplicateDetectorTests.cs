using ROMerator.Core.Collection;
using ROMerator.Data.Enums;

namespace ROMerator.Core.Tests;

public class DuplicateDetectorTests
{
    [Fact]
    public void ApplyDuplicateFlags_marks_container_and_similar_title_groups()
    {
        var entries = new List<PlatformLibraryEntry>
        {
            CreateEntry(1, "game-a.nes", "Game A", "abc"),
            CreateEntry(2, "game-a.nes", "Game A", "abc"),
            CreateEntry(3, "game-b.nes", "Game B", "def"),
            CreateEntry(4, "Super Mario Bros.nes", "Super Mario Bros", "ghi"),
            CreateEntry(5, "Super Mario Bros (U) [!].nes", "Super Mario Bros (U) [!]", "jkl")
        };

        DuplicateDetector.ApplyDuplicateFlags(entries);

        Assert.Equal(DuplicateKind.ContainerHash, entries[0].DuplicateKind);
        Assert.Equal(DuplicateKind.ContainerHash, entries[1].DuplicateKind);
        Assert.Equal(DuplicateKind.None, entries[2].DuplicateKind);
        Assert.Equal(DuplicateKind.SimilarFilename, entries[3].DuplicateKind);
        Assert.Equal(DuplicateKind.SimilarFilename, entries[4].DuplicateKind);
    }

    [Fact]
    public void ApplyDuplicateFlags_marks_inner_hash_when_container_hashes_differ()
    {
        var entries = new List<PlatformLibraryEntry>
        {
            CreateArchiveEntry(1, "game-a.zip", "Game A", containerSha1: "zip-a", innerSha1: "rom-a"),
            CreateArchiveEntry(2, "game-a.7z", "Game A", containerSha1: "zip-b", innerSha1: "rom-a"),
            CreateArchiveEntry(3, "game-c.zip", "Game C", containerSha1: "zip-c", innerSha1: "rom-c")
        };

        DuplicateDetector.ApplyDuplicateFlags(entries);

        Assert.Equal(DuplicateKind.InnerHash, entries[0].DuplicateKind);
        Assert.Equal(DuplicateKind.InnerHash, entries[1].DuplicateKind);
        Assert.Equal(DuplicateKind.None, entries[2].DuplicateKind);
    }

    [Fact]
    public void ApplyDuplicateFlags_prefers_container_hash_over_inner_hash()
    {
        var entries = new List<PlatformLibraryEntry>
        {
            CreateArchiveEntry(1, "game-a.zip", "Game A", containerSha1: "zip-a", innerSha1: "rom-a"),
            CreateArchiveEntry(2, "game-a (copy).zip", "Game A", containerSha1: "zip-a", innerSha1: "rom-a"),
            CreateArchiveEntry(3, "game-a.7z", "Game A", containerSha1: "zip-b", innerSha1: "rom-a")
        };

        DuplicateDetector.ApplyDuplicateFlags(entries);

        Assert.Equal(DuplicateKind.ContainerHash, entries[0].DuplicateKind);
        Assert.Equal(DuplicateKind.ContainerHash, entries[1].DuplicateKind);
        Assert.Equal(DuplicateKind.InnerHash, entries[2].DuplicateKind);
    }

    [Fact]
    public void ApplyDuplicateFlags_groups_region_variants_by_title()
    {
        var entries = new List<PlatformLibraryEntry>
        {
            CreateEntry(1, "Amidar (USA).nes", "Amidar (USA)", "aaa"),
            CreateEntry(2, "Amidar (Europe).nes", "Amidar (Europe)", "bbb"),
            CreateEntry(3, "Zelda.nes", "Zelda", "ccc")
        };

        DuplicateDetector.ApplyDuplicateFlags(entries);

        Assert.Equal(DuplicateKind.SimilarFilename, entries[0].DuplicateKind);
        Assert.Equal(DuplicateKind.SimilarFilename, entries[1].DuplicateKind);
        Assert.Equal(DuplicateKind.None, entries[2].DuplicateKind);
    }

    [Fact]
    public void ApplyDuplicateFlags_marks_similar_title_against_container_duplicate_group()
    {
        var entries = new List<PlatformLibraryEntry>
        {
            CreateEntry(1, "Amidar (USA).zip", "Amidar (USA)", "hash-a"),
            CreateEntry(2, "Amidar (USA).zip", "Amidar (USA)", "hash-a"),
            CreateEntry(3, "Amidar (USA).7z", "Amidar (USA)", "hash-b")
        };

        DuplicateDetector.ApplyDuplicateFlags(entries);

        Assert.Equal(DuplicateKind.ContainerHash, entries[0].DuplicateKind);
        Assert.Equal(DuplicateKind.ContainerHash, entries[1].DuplicateKind);
        Assert.Equal(DuplicateKind.SimilarFilename, entries[2].DuplicateKind);
    }

    [Fact]
    public void ApplyDuplicateFlags_does_not_group_sequels_or_series_entries()
    {
        var entries = new List<PlatformLibraryEntry>
        {
            CreateEntry(1, "Alien.nes", "Alien", "aaa"),
            CreateEntry(2, "Alien 2.nes", "Alien 2", "bbb"),
            CreateEntry(3, "Alien Greed.nes", "Alien Greed", "ccc"),
            CreateEntry(4, "Alien Greed 2.nes", "Alien Greed 2", "ddd")
        };

        DuplicateDetector.ApplyDuplicateFlags(entries);

        Assert.All(entries, entry => Assert.Equal(DuplicateKind.None, entry.DuplicateKind));
    }

    private static PlatformLibraryEntry CreateEntry(long id, string filename, string gameTitle, string sha1)
    {
        return new PlatformLibraryEntry
        {
            FileId = id,
            GameTitle = gameTitle,
            Filename = filename,
            SizeBytes = 100,
            AbsolutePath = $@"C:\Roms\{filename}",
            Sha1 = sha1,
            ContainerSha1 = sha1,
            PrimaryInnerSha1 = sha1
        };
    }

    private static PlatformLibraryEntry CreateArchiveEntry(
        long id,
        string filename,
        string gameTitle,
        string containerSha1,
        string innerSha1)
    {
        return new PlatformLibraryEntry
        {
            FileId = id,
            GameTitle = gameTitle,
            Filename = filename,
            SizeBytes = 100,
            AbsolutePath = $@"C:\Roms\{filename}",
            Sha1 = containerSha1,
            ContainerSha1 = containerSha1,
            PrimaryInnerSha1 = innerSha1,
            ContainerType = filename.EndsWith(".7z", StringComparison.OrdinalIgnoreCase)
                ? ContainerType.SevenZip
                : ContainerType.Zip
        };
    }
}

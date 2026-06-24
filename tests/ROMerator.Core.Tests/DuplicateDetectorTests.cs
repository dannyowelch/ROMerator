using ROMerator.Core.Collection;

namespace ROMerator.Core.Tests;

public class DuplicateDetectorTests
{
    [Fact]
    public void ApplyDuplicateFlags_marks_hash_and_name_size_groups()
    {
        var entries = new List<CollectionEntry>
        {
            CreateEntry(1, "game-a.nes", 100, "abc"),
            CreateEntry(2, "game-a.nes", 100, "abc"),
            CreateEntry(3, "game-b.nes", 200, "def"),
            CreateEntry(4, "copy.nes", 300, "ghi"),
            CreateEntry(5, "copy.nes", 300, "jkl")
        };

        DuplicateDetector.ApplyDuplicateFlags(entries);

        Assert.Equal(DuplicateKind.Hash, entries[0].DuplicateKind);
        Assert.Equal(DuplicateKind.Hash, entries[1].DuplicateKind);
        Assert.Equal(DuplicateKind.None, entries[2].DuplicateKind);
        Assert.Equal(DuplicateKind.NameAndSize, entries[3].DuplicateKind);
        Assert.Equal(DuplicateKind.NameAndSize, entries[4].DuplicateKind);
    }

    private static CollectionEntry CreateEntry(long id, string filename, long size, string sha1)
    {
        return new CollectionEntry
        {
            FileId = id,
            GameTitle = filename,
            Filename = filename,
            SizeBytes = size,
            AbsolutePath = $@"C:\Roms\{filename}",
            Sha1 = sha1
        };
    }
}

using ROMerator.Core.Collection;
using ROMerator.Data.Enums;

namespace ROMerator.Core.Tests;

public class CollectionCompareServiceTests
{
    [Fact]
    public void Compare_marks_cross_collection_matches_with_container_priority()
    {
        var service = CreateService();
        var left = CreateEntry(1, 10, "game-a.nes", "Game A", size: 100, containerSha1: "abc", innerSha1: "abc");
        var rightSameContainer = CreateEntry(2, 20, "game-a-copy.nes", "Game A Copy", size: 100, containerSha1: "abc", innerSha1: "abc");
        var rightInnerOnly = CreateEntry(3, 20, "game-b.7z", "Game B", size: 200, containerSha1: "zip-b", innerSha1: "inner-b");
        var rightUnique = CreateEntry(4, 20, "game-c.nes", "Game C", size: 300, containerSha1: "ccc", innerSha1: "ccc");

        var result = service.CompareEntries(
            [left],
            [rightSameContainer, rightInnerOnly, rightUnique],
            new CollectionCompareOptions());

        Assert.Equal(CrossCollectionMatchKind.ContainerHash, result.LeftEntries[0].MatchKind);
        Assert.Equal(CrossCollectionMatchKind.ContainerHash, FindRight(result, 2)!.MatchKind);
        Assert.Equal(CrossCollectionMatchKind.None, FindRight(result, 4)!.MatchKind);
    }

    [Fact]
    public void Compare_marks_inner_hash_when_container_hashes_differ()
    {
        var service = CreateService();
        var left = CreateEntry(1, 10, "game-a.zip", "Game A", size: 100, containerSha1: "zip-a", innerSha1: "rom-a");
        var right = CreateEntry(2, 20, "game-a.7z", "Game A", size: 120, containerSha1: "zip-b", innerSha1: "rom-a");

        var result = service.CompareEntries([left], [right], new CollectionCompareOptions());

        Assert.Equal(CrossCollectionMatchKind.InnerHash, result.LeftEntries[0].MatchKind);
        Assert.Equal(CrossCollectionMatchKind.InnerHash, result.RightEntries[0].MatchKind);
    }

    [Fact]
    public void Compare_marks_name_and_size_matches()
    {
        var service = CreateService();
        var left = CreateEntry(1, 10, "game-a.nes", "Game A", size: 512, containerSha1: "aaa", innerSha1: "aaa");
        var right = CreateEntry(2, 20, "game-a.nes", "Different Title", size: 512, containerSha1: "bbb", innerSha1: "bbb");

        var result = service.CompareEntries([left], [right], new CollectionCompareOptions());

        Assert.Equal(CrossCollectionMatchKind.NameAndSize, result.LeftEntries[0].MatchKind);
        Assert.Equal(CrossCollectionMatchKind.NameAndSize, result.RightEntries[0].MatchKind);
    }

    [Fact]
    public void Compare_hides_entries_when_filter_enabled()
    {
        var service = CreateService();
        var left = CreateEntry(1, 10, "game-a.nes", "Game A", size: 100, containerSha1: "abc", innerSha1: "abc");
        var rightMatched = CreateEntry(2, 20, "game-a.nes", "Game A", size: 100, containerSha1: "abc", innerSha1: "abc");
        var rightUnique = CreateEntry(3, 20, "game-z.nes", "Game Z", size: 200, containerSha1: "zzz", innerSha1: "zzz");

        var result = service.CompareEntries(
            [left],
            [rightMatched, rightUnique],
            new CollectionCompareOptions
            {
                HideContainerMatches = true,
                HideInnerMatches = true,
                HideNameAndSizeMatches = true
            });

        Assert.Empty(result.LeftEntries);
        Assert.Single(result.RightEntries);
        Assert.Equal(3, result.RightEntries[0].Entry.FileId);
        Assert.Equal(1, result.LeftHiddenCount);
        Assert.Equal(1, result.RightHiddenCount);
    }

    [Fact]
    public void Compare_keeps_left_visible_when_hide_matches_on_right_only()
    {
        var service = CreateService();
        var left = CreateEntry(1, 10, "game-a.nes", "Game A", size: 100, containerSha1: "abc", innerSha1: "abc");
        var rightMatched = CreateEntry(2, 20, "game-a.nes", "Game A", size: 100, containerSha1: "abc", innerSha1: "abc");
        var rightUnique = CreateEntry(3, 20, "game-z.nes", "Game Z", size: 200, containerSha1: "zzz", innerSha1: "zzz");

        var result = service.CompareEntries(
            [left],
            [rightMatched, rightUnique],
            new CollectionCompareOptions
            {
                HideContainerMatches = true,
                HideInnerMatches = true,
                HideNameAndSizeMatches = true,
                HideMatchesOnRightOnly = true
            });

        Assert.Single(result.LeftEntries);
        Assert.Equal(1, result.LeftEntries[0].Entry.FileId);
        Assert.Single(result.RightEntries);
        Assert.Equal(3, result.RightEntries[0].Entry.FileId);
        Assert.Equal(0, result.LeftHiddenCount);
        Assert.Equal(1, result.RightHiddenCount);
    }

    private static ComparedLibraryEntry? FindRight(CollectionCompareResult result, long fileId) =>
        result.RightEntries.FirstOrDefault(entry => entry.Entry.FileId == fileId);

    private static CollectionCompareService CreateService() =>
        new(new PlatformLibraryService(null!, null!));

    private static PlatformLibraryEntry CreateEntry(
        long fileId,
        long collectionId,
        string filename,
        string gameTitle,
        long size,
        string containerSha1,
        string innerSha1) =>
        new()
        {
            FileId = fileId,
            CollectionId = collectionId,
            GameTitle = gameTitle,
            Filename = filename,
            SizeBytes = size,
            AbsolutePath = $@"C:\collection\{filename}",
            ContainerSha1 = containerSha1,
            PrimaryInnerSha1 = innerSha1,
            Sha1 = containerSha1,
            ContainerType = ContainerType.None,
            Status = FileStatus.Active,
            CollectionName = $"Collection {collectionId}",
            PlatformId = 1,
            SearchText = $"{gameTitle}\n{filename}"
        };
}

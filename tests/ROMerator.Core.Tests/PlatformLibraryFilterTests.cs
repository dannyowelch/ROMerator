using ROMerator.Core.Collection;

namespace ROMerator.Core.Tests;

public class PlatformLibraryFilterTests
{
    private readonly PlatformLibraryService _service = new(null!, null!);

    [Fact]
    public void FilterLibrary_duplicatesOnly_excludes_unique_entries()
    {
        var entries = CreateMixedEntries();

        var filtered = _service.FilterLibrary(entries, duplicatesOnly: true);

        Assert.Equal(3, filtered.Count);
        Assert.All(filtered, entry => Assert.NotEqual(DuplicateKind.None, entry.DuplicateKind));
    }

    [Fact]
    public void FilterLibrary_uniqueOnly_excludes_duplicate_entries()
    {
        var entries = CreateMixedEntries();

        var filtered = _service.FilterLibrary(entries, uniqueOnly: true);

        Assert.Equal(2, filtered.Count);
        Assert.All(filtered, entry => Assert.Equal(DuplicateKind.None, entry.DuplicateKind));
        Assert.Contains(filtered, entry => entry.FileId == 3);
        Assert.Contains(filtered, entry => entry.FileId == 5);
    }

    [Fact]
    public void FilterLibrary_duplicatesOnly_takes_precedence_over_uniqueOnly()
    {
        var entries = CreateMixedEntries();

        var filtered = _service.FilterLibrary(entries, duplicatesOnly: true, uniqueOnly: true);

        Assert.Equal(3, filtered.Count);
        Assert.All(filtered, entry => Assert.NotEqual(DuplicateKind.None, entry.DuplicateKind));
    }

    [Fact]
    public void FilterLibrary_uniqueOnly_composes_with_search()
    {
        var entries = CreateMixedEntries();

        var filtered = _service.FilterLibrary(entries, searchText: "Zelda", uniqueOnly: true);

        var entry = Assert.Single(filtered);
        Assert.Equal(5, entry.FileId);
        Assert.Equal(DuplicateKind.None, entry.DuplicateKind);
    }

    private static List<PlatformLibraryEntry> CreateMixedEntries() =>
    [
        CreateEntry(1, "game-a.nes", "Game A", DuplicateKind.ContainerHash, "game-a"),
        CreateEntry(2, "game-a (copy).nes", "Game A", DuplicateKind.ContainerHash, "game-a copy"),
        CreateEntry(3, "game-b.nes", "Game B", DuplicateKind.None, "game-b"),
        CreateEntry(4, "Amidar (USA).nes", "Amidar (USA)", DuplicateKind.SimilarFilename, "amidar usa"),
        CreateEntry(5, "Zelda.nes", "Zelda", DuplicateKind.None, "zelda")
    ];

    private static PlatformLibraryEntry CreateEntry(
        long id,
        string filename,
        string gameTitle,
        DuplicateKind duplicateKind,
        string searchText) =>
        new()
        {
            FileId = id,
            GameTitle = gameTitle,
            Filename = filename,
            SizeBytes = 100,
            AbsolutePath = $@"C:\Roms\{filename}",
            DuplicateKind = duplicateKind,
            SearchText = searchText
        };
}

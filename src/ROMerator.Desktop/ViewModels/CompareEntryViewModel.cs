using ROMerator.Core.Collection;

namespace ROMerator.Desktop.ViewModels;

public sealed class CompareEntryViewModel
{
    public required long FileId { get; init; }

    public required string GameTitle { get; init; }

    public required string Filename { get; init; }

    public required string SizeDisplay { get; init; }

    public required string AbsolutePath { get; init; }

    public required string Sha1Display { get; init; }

    public required string ContainerDisplay { get; init; }

    public required string StatusDisplay { get; init; }

    public required string CollectionDisplay { get; init; }

    public required string MatchLabel { get; init; }

    public CrossCollectionMatchKind MatchKind { get; init; }

    public static CompareEntryViewModel FromComparedEntry(ComparedLibraryEntry comparedEntry) =>
        FromEntry(comparedEntry.Entry, comparedEntry.MatchKind);

    public static CompareEntryViewModel FromEntry(
        PlatformLibraryEntry entry,
        CrossCollectionMatchKind matchKind = CrossCollectionMatchKind.None)
    {
        var collectionEntry = CollectionEntryViewModel.FromEntry(entry, showPlatformColumn: true);

        return new CompareEntryViewModel
        {
            FileId = collectionEntry.FileId,
            GameTitle = collectionEntry.GameTitle,
            Filename = collectionEntry.Filename,
            SizeDisplay = collectionEntry.SizeDisplay,
            AbsolutePath = collectionEntry.AbsolutePath,
            Sha1Display = collectionEntry.Sha1Display,
            ContainerDisplay = collectionEntry.ContainerDisplay,
            StatusDisplay = collectionEntry.StatusDisplay,
            CollectionDisplay = collectionEntry.SourceDisplay,
            MatchKind = matchKind,
            MatchLabel = matchKind switch
            {
                CrossCollectionMatchKind.ContainerHash => "Container match",
                CrossCollectionMatchKind.InnerHash => "Content match",
                CrossCollectionMatchKind.NameAndSize => "Name & size match",
                _ => string.Empty
            }
        };
    }
}

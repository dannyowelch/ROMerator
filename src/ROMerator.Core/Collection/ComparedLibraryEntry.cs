namespace ROMerator.Core.Collection;

public sealed class ComparedLibraryEntry
{
    public required PlatformLibraryEntry Entry { get; init; }

    public CrossCollectionMatchKind MatchKind { get; init; }
}

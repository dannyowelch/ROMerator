namespace ROMerator.Core.Collection;

public sealed record CollectionCompareResult(
    IReadOnlyList<ComparedLibraryEntry> LeftEntries,
    IReadOnlyList<ComparedLibraryEntry> RightEntries,
    int LeftTotalCount,
    int RightTotalCount,
    int LeftHiddenCount,
    int RightHiddenCount);

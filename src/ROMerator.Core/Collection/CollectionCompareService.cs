namespace ROMerator.Core.Collection;

public sealed class CollectionCompareService
{
    private readonly PlatformLibraryService _libraryService;

    public CollectionCompareService(PlatformLibraryService libraryService)
    {
        _libraryService = libraryService;
    }

    public CollectionCompareResult Compare(
        long platformId,
        long leftCollectionId,
        IReadOnlyList<long> rightCollectionIds,
        CollectionCompareOptions options)
    {
        var leftEntries = _libraryService.LoadPlatformLibraryForCollection(
            platformId,
            leftCollectionId,
            options.IncludeMissing,
            applyDuplicateDetection: false);

        var rightEntries = new List<PlatformLibraryEntry>();
        foreach (var collectionId in rightCollectionIds.Where(id => id != leftCollectionId).Distinct())
        {
            rightEntries.AddRange(_libraryService.LoadPlatformLibraryForCollection(
                platformId,
                collectionId,
                options.IncludeMissing,
                applyDuplicateDetection: false));
        }

        return CompareEntries(leftEntries, rightEntries, options);
    }

    public CollectionCompareResult CompareEntries(
        IReadOnlyList<PlatformLibraryEntry> leftEntries,
        IReadOnlyList<PlatformLibraryEntry> rightEntries,
        CollectionCompareOptions options)
    {
        var comparedLeft = leftEntries
            .Select(entry => new ComparedLibraryEntry
            {
                Entry = entry,
                MatchKind = DetermineMatchKind(entry, rightEntries)
            })
            .ToList();

        var comparedRight = rightEntries
            .Select(entry => new ComparedLibraryEntry
            {
                Entry = entry,
                MatchKind = DetermineMatchKind(entry, leftEntries)
            })
            .ToList();

        var filteredLeft = FilterComparedEntries(
            comparedLeft,
            options,
            applyMatchFilters: !options.HideMatchesOnRightOnly);
        var filteredRight = FilterComparedEntries(comparedRight, options, applyMatchFilters: true);

        return new CollectionCompareResult(
            filteredLeft,
            filteredRight,
            comparedLeft.Count,
            comparedRight.Count,
            comparedLeft.Count - filteredLeft.Count,
            comparedRight.Count - filteredRight.Count);
    }

    public IReadOnlyList<long> GetCollectionIdsWithContent(long platformId, bool includeMissing = false) =>
        _libraryService.LoadPlatformLibrary(platformId, includeMissing, applyDuplicateDetection: false)
            .Select(entry => entry.CollectionId)
            .Distinct()
            .ToList();

    private static CrossCollectionMatchKind DetermineMatchKind(
        PlatformLibraryEntry entry,
        IReadOnlyList<PlatformLibraryEntry> otherSide)
    {
        if (otherSide.Count == 0)
        {
            return CrossCollectionMatchKind.None;
        }

        if (HasContainerMatch(entry, otherSide))
        {
            return CrossCollectionMatchKind.ContainerHash;
        }

        if (HasInnerMatch(entry, otherSide))
        {
            return CrossCollectionMatchKind.InnerHash;
        }

        if (HasNameAndSizeMatch(entry, otherSide))
        {
            return CrossCollectionMatchKind.NameAndSize;
        }

        return CrossCollectionMatchKind.None;
    }

    private static bool HasContainerMatch(
        PlatformLibraryEntry entry,
        IReadOnlyList<PlatformLibraryEntry> otherSide)
    {
        if (string.IsNullOrWhiteSpace(entry.ContainerSha1))
        {
            return false;
        }

        return otherSide.Any(other =>
            !string.IsNullOrWhiteSpace(other.ContainerSha1)
            && string.Equals(entry.ContainerSha1, other.ContainerSha1, StringComparison.OrdinalIgnoreCase));
    }

    private static bool HasInnerMatch(
        PlatformLibraryEntry entry,
        IReadOnlyList<PlatformLibraryEntry> otherSide)
    {
        if (string.IsNullOrWhiteSpace(entry.PrimaryInnerSha1))
        {
            return false;
        }

        return otherSide.Any(other =>
            !string.IsNullOrWhiteSpace(other.PrimaryInnerSha1)
            && string.Equals(entry.PrimaryInnerSha1, other.PrimaryInnerSha1, StringComparison.OrdinalIgnoreCase));
    }

    private static bool HasNameAndSizeMatch(
        PlatformLibraryEntry entry,
        IReadOnlyList<PlatformLibraryEntry> otherSide) =>
        otherSide.Any(other =>
            entry.SizeBytes == other.SizeBytes
            && string.Equals(entry.Filename, other.Filename, StringComparison.OrdinalIgnoreCase));

    private static IReadOnlyList<ComparedLibraryEntry> FilterComparedEntries(
        IReadOnlyList<ComparedLibraryEntry> entries,
        CollectionCompareOptions options,
        bool applyMatchFilters)
    {
        IEnumerable<ComparedLibraryEntry> filtered = entries;

        if (applyMatchFilters)
        {
            filtered = filtered.Where(entry => !ShouldHide(entry, options));
        }

        if (!string.IsNullOrWhiteSpace(options.SearchText))
        {
            var query = options.SearchText.Trim();
            filtered = filtered.Where(entry =>
                entry.Entry.SearchText.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        return filtered
            .OrderBy(entry => entry.Entry.GameTitle, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Entry.Filename, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool ShouldHide(ComparedLibraryEntry entry, CollectionCompareOptions options) =>
        entry.MatchKind switch
        {
            CrossCollectionMatchKind.ContainerHash => options.HideContainerMatches,
            CrossCollectionMatchKind.InnerHash => options.HideInnerMatches,
            CrossCollectionMatchKind.NameAndSize => options.HideNameAndSizeMatches,
            _ => false
        };
}

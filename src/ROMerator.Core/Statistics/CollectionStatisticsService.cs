using ROMerator.Core.Collection;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Statistics;

public sealed record DuplicateKindSummary(
    int ContainerHashCount,
    int InnerHashCount,
    int SimilarFilenameCount);

public sealed record PlatformDuplicateSummary(
    long PlatformId,
    string PlatformName,
    int ContainerHashCount,
    int InnerHashCount,
    int SimilarFilenameCount);

public sealed record StorageSummary(
    long TotalActiveBytes,
    long ContainerDuplicateWastedBytes,
    long InnerDuplicateWastedBytes,
    long EffectiveUniqueBytes);

public sealed record CollectionStatisticsSnapshot(
    int TotalActiveFiles,
    StorageSummary Storage,
    RomSetCoverageStats RomSetCoverage,
    Sha1DuplicateStats FileSha1Duplicates,
    Sha1DuplicateStats InnerSha1Duplicates,
    DuplicateKindSummary DuplicateSummary,
    IReadOnlyList<EntityFileStats> CollectionStats,
    IReadOnlyList<EntityFileStats> PlatformStats,
    IReadOnlyList<LabelCountStats> ExtensionBreakdown,
    IReadOnlyList<LabelCountStats> ContainerTypeBreakdown,
    IReadOnlyList<LabelCountStats> FileStatusBreakdown,
    IReadOnlyList<PlatformDuplicateSummary> PlatformDuplicateSummaries);

public sealed class CollectionStatisticsService
{
    private readonly IStatisticsRepository _statisticsRepository;
    private readonly PlatformLibraryService _libraryService;

    public CollectionStatisticsService(
        IStatisticsRepository statisticsRepository,
        PlatformLibraryService libraryService)
    {
        _statisticsRepository = statisticsRepository;
        _libraryService = libraryService;
    }

    public CollectionStatisticsSnapshot BuildSnapshot(IProgress<string>? progress = null)
    {
        progress?.Report("Loading catalog totals…");

        var totalActiveFiles = _statisticsRepository.GetTotalActiveFileCount();
        var totalActiveBytes = _statisticsRepository.GetTotalActiveBytes();
        var fileSha1Duplicates = _statisticsRepository.GetFileSha1DuplicateStats();
        var innerSha1Duplicates = _statisticsRepository.GetInnerSha1DuplicateStats();
        var romSetCoverage = _statisticsRepository.GetRomSetCoverageStats();

        progress?.Report("Analyzing duplicates…");
        var (duplicateSummary, platformDuplicateSummaries, containerWaste, innerWaste) =
            ComputeDuplicateSummaries(progress);

        var effectiveUniqueBytes = Math.Max(0, totalActiveBytes - containerWaste - innerWaste);
        var storage = new StorageSummary(
            totalActiveBytes,
            containerWaste,
            innerWaste,
            effectiveUniqueBytes);

        progress?.Report("Loading breakdowns…");

        var collectionStats = _statisticsRepository.GetFileStatsByCollection();
        var platformStats = _statisticsRepository.GetFileStatsByPlatform();
        var extensionBreakdown = _statisticsRepository.GetExtensionBreakdown();
        var containerTypeBreakdown = _statisticsRepository.GetContainerTypeBreakdown();
        var fileStatusBreakdown = _statisticsRepository.GetFileStatusBreakdown();

        return new CollectionStatisticsSnapshot(
            totalActiveFiles,
            storage,
            romSetCoverage,
            fileSha1Duplicates,
            innerSha1Duplicates,
            duplicateSummary,
            collectionStats,
            platformStats,
            extensionBreakdown,
            containerTypeBreakdown,
            fileStatusBreakdown,
            platformDuplicateSummaries);
    }

    private (DuplicateKindSummary, IReadOnlyList<PlatformDuplicateSummary>, long ContainerWaste, long InnerWaste)
        ComputeDuplicateSummaries(IProgress<string>? progress)
    {
        var platformIds = _libraryService.GetPlatformIdsWithLibraryContent(includeMissing: false);
        var platformSummaries = new List<PlatformDuplicateSummary>();
        int containerTotal = 0;
        int innerTotal = 0;
        int similarTotal = 0;
        long containerWaste = 0;
        long innerWaste = 0;
        int processed = 0;

        foreach (var platformId in platformIds)
        {
            processed++;
            progress?.Report($"Analyzing duplicates ({processed}/{platformIds.Count})…");

            var entries = _libraryService.LoadPlatformLibrary(platformId, includeMissing: false);
            if (entries.Count == 0)
            {
                continue;
            }

            var summary = _libraryService.Summarize(entries);
            var platformName = entries[0].PlatformName ?? $"Platform {platformId}";
            var (platformContainerWaste, platformInnerWaste) = SumDuplicateWaste(entries);

            containerTotal += summary.ContainerHashDuplicateCount;
            innerTotal += summary.InnerHashDuplicateCount;
            similarTotal += summary.SimilarFilenameDuplicateCount;
            containerWaste += platformContainerWaste;
            innerWaste += platformInnerWaste;

            if (summary.ContainerHashDuplicateCount > 0 ||
                summary.InnerHashDuplicateCount > 0 ||
                summary.SimilarFilenameDuplicateCount > 0)
            {
                platformSummaries.Add(new PlatformDuplicateSummary(
                    platformId,
                    platformName,
                    summary.ContainerHashDuplicateCount,
                    summary.InnerHashDuplicateCount,
                    summary.SimilarFilenameDuplicateCount));
            }
        }

        platformSummaries.Sort((left, right) =>
        {
            var leftTotal = left.ContainerHashCount + left.InnerHashCount + left.SimilarFilenameCount;
            var rightTotal = right.ContainerHashCount + right.InnerHashCount + right.SimilarFilenameCount;
            return rightTotal.CompareTo(leftTotal);
        });

        var duplicateSummary = new DuplicateKindSummary(containerTotal, innerTotal, similarTotal);
        return (duplicateSummary, platformSummaries, containerWaste, innerWaste);
    }

    private static (long ContainerWaste, long InnerWaste) SumDuplicateWaste(IReadOnlyList<PlatformLibraryEntry> entries)
    {
        long containerWaste = 0;
        long innerWaste = 0;

        var containerGroups = entries
            .Where(entry => !string.IsNullOrWhiteSpace(entry.ContainerSha1))
            .GroupBy(entry => entry.ContainerSha1!, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1);

        foreach (var group in containerGroups)
        {
            containerWaste += group.Sum(entry => entry.SizeBytes) - group.Max(entry => entry.SizeBytes);
        }

        var innerGroups = entries
            .Where(entry =>
                entry.DuplicateKind == DuplicateKind.InnerHash &&
                !string.IsNullOrWhiteSpace(entry.PrimaryInnerSha1))
            .GroupBy(entry => entry.PrimaryInnerSha1!, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1);

        foreach (var group in innerGroups)
        {
            innerWaste += group.Sum(entry => entry.SizeBytes) - group.Max(entry => entry.SizeBytes);
        }

        return (containerWaste, innerWaste);
    }
}

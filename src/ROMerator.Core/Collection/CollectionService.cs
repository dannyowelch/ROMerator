using ROMerator.Data.Entities;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Collection;

public sealed class CollectionService
{
    private readonly IGameFileRepository _gameFileRepository;

    public CollectionService(IGameFileRepository gameFileRepository)
    {
        _gameFileRepository = gameFileRepository;
    }

    public IReadOnlyList<CollectionEntry> GetPlatformCollection(
        long platformId,
        bool includeMissing = false,
        string? searchText = null,
        bool duplicatesOnly = false)
    {
        var files = _gameFileRepository.GetByPlatformId(platformId, includeMissing);
        var entries = files.Select(MapToCollectionEntry).ToList();
        DuplicateDetector.ApplyDuplicateFlags(entries);

        IEnumerable<CollectionEntry> filtered = entries;

        if (duplicatesOnly)
        {
            filtered = filtered.Where(entry => entry.DuplicateKind != DuplicateKind.None);
        }

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var query = searchText.Trim();
            filtered = filtered.Where(entry =>
                entry.GameTitle.Contains(query, StringComparison.OrdinalIgnoreCase)
                || entry.Filename.Contains(query, StringComparison.OrdinalIgnoreCase)
                || entry.AbsolutePath.Contains(query, StringComparison.OrdinalIgnoreCase)
                || (entry.Sha1?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return filtered
            .OrderBy(entry => entry.GameTitle, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Filename, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public CollectionSummary Summarize(IReadOnlyList<CollectionEntry> entries)
    {
        var activeCount = entries.Count(entry => entry.Status == FileStatus.Active);
        var hashDuplicates = entries.Count(entry => entry.DuplicateKind == DuplicateKind.Hash);
        var similarFilenameDuplicates = entries.Count(entry => entry.DuplicateKind == DuplicateKind.SimilarFilename);

        return new CollectionSummary(
            TotalCount: entries.Count,
            ActiveCount: activeCount,
            HashDuplicateCount: hashDuplicates,
            SimilarFilenameDuplicateCount: similarFilenameDuplicates);
    }

    private static CollectionEntry MapToCollectionEntry(PlatformGameFile platformGameFile)
    {
        var file = platformGameFile.File;
        return new CollectionEntry
        {
            FileId = file.Id,
            GameTitle = GameTitleHelper.FromFilename(file.Filename),
            Filename = file.Filename,
            SizeBytes = file.Size,
            AbsolutePath = file.AbsolutePath,
            Sha1 = file.Sha1,
            ContainerType = file.ContainerType,
            Status = file.Status,
            ScanLocationPath = platformGameFile.ScanLocationPath,
            ArchiveEntryCount = platformGameFile.ArchiveEntryCount
        };
    }
}

public sealed record CollectionSummary(
    int TotalCount,
    int ActiveCount,
    int HashDuplicateCount,
    int SimilarFilenameDuplicateCount);

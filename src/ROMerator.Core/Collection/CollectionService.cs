using ROMerator.Data.Entities;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Collection;

public sealed class CollectionService
{
    private readonly IGameFileRepository _gameFileRepository;
    private readonly IRomSetRepository _romSetRepository;

    public CollectionService(
        IGameFileRepository gameFileRepository,
        IRomSetRepository romSetRepository)
    {
        _gameFileRepository = gameFileRepository;
        _romSetRepository = romSetRepository;
    }

    public IReadOnlyList<CollectionEntry> GetPlatformCollection(
        long platformId,
        bool includeMissing = false,
        string? searchText = null,
        bool duplicatesOnly = false)
    {
        var files = _gameFileRepository.GetByPlatformId(platformId, includeMissing);
        var romSets = _romSetRepository.GetByPlatformId(platformId);
        var setContext = BuildSetContext(romSets, files);

        var entries = files
            .Where(platformFile => !setContext.HiddenMemberFileIds.Contains(platformFile.File.Id))
            .Select(platformFile => MapToCollectionEntry(platformFile, setContext))
            .ToList();

        DuplicateDetector.ApplyDuplicateFlags(entries);

        IEnumerable<CollectionEntry> filtered = entries;

        if (duplicatesOnly)
        {
            filtered = filtered.Where(entry => entry.DuplicateKind != DuplicateKind.None);
        }

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var query = searchText.Trim();
            filtered = filtered.Where(entry => MatchesSearch(entry, query, setContext));
        }

        return filtered
            .OrderBy(entry => entry.GameTitle, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Filename, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public IReadOnlyList<RomSetMemberDetail> GetSetMembers(long setId) =>
        _romSetRepository.GetMemberDetails(setId);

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

    private static bool MatchesSearch(CollectionEntry entry, string query, CollectionSetContext setContext)
    {
        if (entry.GameTitle.Contains(query, StringComparison.OrdinalIgnoreCase)
            || entry.Filename.Contains(query, StringComparison.OrdinalIgnoreCase)
            || entry.AbsolutePath.Contains(query, StringComparison.OrdinalIgnoreCase)
            || (entry.FolderPath?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
            || (entry.ScanLocationDescription?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
            || (entry.Sha1?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return true;
        }

        if (entry.RomSetId is null)
        {
            return false;
        }

        if (!setContext.MemberDetailsBySetId.TryGetValue(entry.RomSetId.Value, out var members))
        {
            return false;
        }

        return members.Any(member =>
            member.Filename.Contains(query, StringComparison.OrdinalIgnoreCase)
            || member.AbsolutePath.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private CollectionSetContext BuildSetContext(
        IReadOnlyList<PlatformRomSet> romSets,
        IReadOnlyList<PlatformGameFile> files)
    {
        var fileById = files.ToDictionary(item => item.File.Id, item => item.File);
        var hiddenMemberFileIds = new HashSet<long>();
        var primarySetByFileId = new Dictionary<long, PlatformRomSet>();
        var memberDetailsBySetId = new Dictionary<long, IReadOnlyList<RomSetMemberDetail>>();

        foreach (var romSet in romSets)
        {
            primarySetByFileId[romSet.PrimaryFileId] = romSet;
            memberDetailsBySetId[romSet.Id] = _romSetRepository.GetMemberDetails(romSet.Id);

            foreach (var member in romSet.Members)
            {
                if (member.FileId != romSet.PrimaryFileId)
                {
                    hiddenMemberFileIds.Add(member.FileId);
                }
            }
        }

        return new CollectionSetContext(
            hiddenMemberFileIds,
            primarySetByFileId,
            fileById,
            memberDetailsBySetId);
    }

    private static CollectionEntry MapToCollectionEntry(
        PlatformGameFile platformGameFile,
        CollectionSetContext setContext)
    {
        var file = platformGameFile.File;
        setContext.PrimarySetByFileId.TryGetValue(file.Id, out var romSet);

        var gameTitle = romSet?.DisplayTitle ?? GameTitleHelper.FromFilename(file.Filename);
        var sizeBytes = file.Size;
        var memberCount = 0;
        var filename = file.Filename;

        if (romSet is not null)
        {
            memberCount = romSet.Members.Count;
            if (romSet.SetType is RomSetType.CueBin or RomSetType.Folder)
            {
                sizeBytes = romSet.Members
                    .Select(member => setContext.FileById.GetValueOrDefault(member.FileId))
                    .Where(memberFile => memberFile is not null)
                    .Sum(memberFile => memberFile!.Size);
            }

            if (romSet.SetType == RomSetType.Folder)
            {
                filename = $"{memberCount} file(s)";
            }
        }

        return new CollectionEntry
        {
            FileId = file.Id,
            RomSetId = romSet?.Id,
            GameTitle = gameTitle,
            Filename = filename,
            SizeBytes = sizeBytes,
            AbsolutePath = romSet?.FolderPath ?? file.AbsolutePath,
            FolderPath = romSet?.FolderPath,
            Sha1 = file.Sha1,
            ContainerType = file.ContainerType,
            Status = file.Status,
            ScanLocationPath = platformGameFile.ScanLocationPath,
            ScanLocationDescription = platformGameFile.ScanLocationDescription,
            ArchiveEntryCount = platformGameFile.ArchiveEntryCount,
            RomSetType = romSet?.SetType,
            RomSetSource = romSet?.Source,
            RomSetMemberCount = memberCount
        };
    }

    private sealed record CollectionSetContext(
        HashSet<long> HiddenMemberFileIds,
        Dictionary<long, PlatformRomSet> PrimarySetByFileId,
        Dictionary<long, GameFile> FileById,
        Dictionary<long, IReadOnlyList<RomSetMemberDetail>> MemberDetailsBySetId);
}

public sealed record CollectionSummary(
    int TotalCount,
    int ActiveCount,
    int HashDuplicateCount,
    int SimilarFilenameDuplicateCount);

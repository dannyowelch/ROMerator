using ROMerator.Core.RomCollections;
using ROMerator.Data.Entities;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Collection;

public sealed class PlatformLibraryService
{
    private readonly IGameFileRepository _gameFileRepository;
    private readonly IRomSetRepository _romSetRepository;

    public PlatformLibraryService(
        IGameFileRepository gameFileRepository,
        IRomSetRepository romSetRepository)
    {
        _gameFileRepository = gameFileRepository;
        _romSetRepository = romSetRepository;
    }

    public IReadOnlyList<PlatformLibraryEntry> GetPlatformLibrary(
        long platformId,
        bool includeMissing = false,
        string? searchText = null,
        bool duplicatesOnly = false) =>
        BuildLibrary(
            _gameFileRepository.GetByPlatformId(platformId, includeMissing),
            _romSetRepository.GetByPlatformId(platformId),
            includeMissing,
            searchText,
            duplicatesOnly);

    public IReadOnlyList<PlatformLibraryEntry> GetCollectionLibrary(
        long collectionId,
        bool includeMissing = false,
        string? searchText = null,
        bool duplicatesOnly = false) =>
        BuildLibrary(
            _gameFileRepository.GetByCollectionId(collectionId, includeMissing),
            _romSetRepository.GetByCollectionId(collectionId),
            includeMissing,
            searchText,
            duplicatesOnly);

    public IReadOnlyList<RomSetMemberDetail> GetSetMembers(long setId) =>
        _romSetRepository.GetMemberDetails(setId);

    public LibrarySummary Summarize(IReadOnlyList<PlatformLibraryEntry> entries)
    {
        var activeCount = entries.Count(entry => entry.Status == FileStatus.Active);
        var hashDuplicates = entries.Count(entry => entry.DuplicateKind == DuplicateKind.Hash);
        var similarFilenameDuplicates = entries.Count(entry => entry.DuplicateKind == DuplicateKind.SimilarFilename);

        return new LibrarySummary(
            TotalCount: entries.Count,
            ActiveCount: activeCount,
            HashDuplicateCount: hashDuplicates,
            SimilarFilenameDuplicateCount: similarFilenameDuplicates);
    }

    private IReadOnlyList<PlatformLibraryEntry> BuildLibrary(
        IReadOnlyList<PlatformGameFile> files,
        IReadOnlyList<PlatformRomSet> romSets,
        bool includeMissing,
        string? searchText,
        bool duplicatesOnly)
    {
        var setContext = BuildSetContext(romSets, files);

        var entries = files
            .Where(platformFile => !setContext.HiddenMemberFileIds.Contains(platformFile.File.Id))
            .Select(platformFile => MapToEntry(platformFile, setContext))
            .ToList();

        DuplicateDetector.ApplyDuplicateFlags(entries);

        IEnumerable<PlatformLibraryEntry> filtered = entries;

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

    private static bool MatchesSearch(PlatformLibraryEntry entry, string query, LibrarySetContext setContext)
    {
        if (entry.GameTitle.Contains(query, StringComparison.OrdinalIgnoreCase)
            || entry.Filename.Contains(query, StringComparison.OrdinalIgnoreCase)
            || entry.AbsolutePath.Contains(query, StringComparison.OrdinalIgnoreCase)
            || (entry.FolderPath?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
            || (entry.CollectionName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
            || (entry.PlatformName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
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

    private LibrarySetContext BuildSetContext(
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

        return new LibrarySetContext(
            hiddenMemberFileIds,
            primarySetByFileId,
            fileById,
            memberDetailsBySetId,
            files.ToDictionary(item => item.File.Id, item => item));
    }

    private static PlatformLibraryEntry MapToEntry(
        PlatformGameFile platformGameFile,
        LibrarySetContext setContext)
    {
        var file = platformGameFile.File;
        setContext.PrimarySetByFileId.TryGetValue(file.Id, out var romSet);
        setContext.FileContextById.TryGetValue(file.Id, out var fileContext);

        var rootPath = fileContext?.CollectionRootPath ?? string.Empty;
        var absolutePath = CollectionPathResolver.ResolveAbsolutePath(rootPath, file.RelativePath);

        var gameTitle = romSet?.DisplayTitle ?? GameTitleHelper.FromFilename(file.Filename);
        var sizeBytes = file.Size;
        var memberCount = 0;
        var filename = file.Filename;
        string? folderAbsolutePath = null;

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

            if (!string.IsNullOrWhiteSpace(romSet.FolderPath))
            {
                folderAbsolutePath = CollectionPathResolver.ResolveAbsolutePath(rootPath, romSet.FolderPath);
            }
        }

        return new PlatformLibraryEntry
        {
            FileId = file.Id,
            RomSetId = romSet?.Id,
            GameTitle = gameTitle,
            Filename = filename,
            SizeBytes = sizeBytes,
            AbsolutePath = folderAbsolutePath ?? absolutePath,
            FolderPath = folderAbsolutePath,
            Sha1 = file.Sha1,
            ContainerType = file.ContainerType,
            Status = file.Status,
            CollectionName = platformGameFile.CollectionName,
            PlatformName = platformGameFile.PlatformName,
            ArchiveEntryCount = platformGameFile.ArchiveEntryCount,
            RomSetType = romSet?.SetType,
            RomSetSource = romSet?.Source,
            RomSetMemberCount = memberCount
        };
    }

    private sealed record LibrarySetContext(
        HashSet<long> HiddenMemberFileIds,
        Dictionary<long, PlatformRomSet> PrimarySetByFileId,
        Dictionary<long, GameFile> FileById,
        Dictionary<long, IReadOnlyList<RomSetMemberDetail>> MemberDetailsBySetId,
        Dictionary<long, PlatformGameFile> FileContextById);
}

public sealed record LibrarySummary(
    int TotalCount,
    int ActiveCount,
    int HashDuplicateCount,
    int SimilarFilenameDuplicateCount);

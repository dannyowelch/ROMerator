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
        bool duplicatesOnly = false,
        bool uniqueOnly = false) =>
        FilterLibrary(
            LoadPlatformLibrary(platformId, includeMissing),
            searchText,
            duplicatesOnly,
            uniqueOnly);

    public IReadOnlyList<PlatformLibraryEntry> GetCollectionLibrary(
        long collectionId,
        bool includeMissing = false,
        string? searchText = null,
        bool duplicatesOnly = false,
        bool uniqueOnly = false) =>
        FilterLibrary(
            LoadCollectionLibrary(collectionId, includeMissing),
            searchText,
            duplicatesOnly,
            uniqueOnly);

    public IReadOnlyList<PlatformLibraryEntry> LoadPlatformLibrary(
        long platformId,
        bool includeMissing = false,
        bool applyDuplicateDetection = true) =>
        BuildLibrary(
            _gameFileRepository.GetByPlatformId(platformId, includeMissing),
            _romSetRepository.GetByPlatformId(platformId),
            includeMissing,
            applyDuplicateDetection);

    public IReadOnlyList<PlatformLibraryEntry> LoadPlatformLibrary(
        long platformId,
        bool includeMissing,
        PlatformLibraryScope scope,
        long? primaryCuratedCollectionId,
        long? primaryArchiveCollectionId,
        PrimaryCollectionTier uniqueExcludeTier)
    {
        return scope switch
        {
            PlatformLibraryScope.PrimaryCurated when primaryCuratedCollectionId is long curatedId =>
                LoadPlatformLibraryForCollection(platformId, curatedId, includeMissing),
            PlatformLibraryScope.PrimaryCurated => [],
            PlatformLibraryScope.PrimaryArchive when primaryArchiveCollectionId is long archiveId =>
                LoadPlatformLibraryForCollection(platformId, archiveId, includeMissing),
            PlatformLibraryScope.PrimaryArchive => [],
            PlatformLibraryScope.UniqueNotInPrimary =>
                LoadPlatformLibraryUniqueNotInCollection(
                    platformId,
                    ResolveExcludeCollectionId(
                        primaryCuratedCollectionId,
                        primaryArchiveCollectionId,
                        uniqueExcludeTier),
                    includeMissing),
            _ => LoadPlatformLibrary(platformId, includeMissing)
        };
    }

    public IReadOnlyList<PlatformLibraryEntry> LoadPlatformLibraryForCollection(
        long platformId,
        long collectionId,
        bool includeMissing = false,
        bool applyDuplicateDetection = true) =>
        BuildLibrary(
            _gameFileRepository.GetByPlatformIdAndCollectionId(platformId, collectionId, includeMissing),
            _romSetRepository.GetByPlatformId(platformId),
            includeMissing,
            applyDuplicateDetection);

    public IReadOnlyList<PlatformLibraryEntry> LoadPlatformLibraryUniqueNotInCollection(
        long platformId,
        long? excludeCollectionId,
        bool includeMissing = false)
    {
        if (excludeCollectionId is null)
        {
            return [];
        }

        var files = _gameFileRepository
            .GetByPlatformId(platformId, includeMissing)
            .Where(file => file.File.CollectionId != excludeCollectionId.Value)
            .ToList();

        return BuildLibrary(
            files,
            _romSetRepository.GetByPlatformId(platformId),
            includeMissing);
    }

    public IReadOnlyList<PlatformLibraryEntry> LoadCollectionLibrary(
        long collectionId,
        bool includeMissing = false,
        bool applyDuplicateDetection = true) =>
        BuildLibrary(
            _gameFileRepository.GetByCollectionId(collectionId, includeMissing),
            _romSetRepository.GetByCollectionId(collectionId),
            includeMissing,
            applyDuplicateDetection);

    public IReadOnlySet<long> GetPlatformIdsWithLibraryContent(bool includeMissing = false) =>
        _gameFileRepository.GetPlatformIdsWithGameFiles(includeMissing);

    public IReadOnlyList<PlatformLibraryEntry> FilterLibrary(
        IReadOnlyList<PlatformLibraryEntry> entries,
        string? searchText = null,
        bool duplicatesOnly = false,
        bool uniqueOnly = false)
    {
        IEnumerable<PlatformLibraryEntry> filtered = entries;

        if (duplicatesOnly)
        {
            filtered = filtered.Where(entry => entry.DuplicateKind != DuplicateKind.None);
        }
        else if (uniqueOnly)
        {
            filtered = filtered.Where(entry => entry.DuplicateKind == DuplicateKind.None);
        }

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var query = searchText.Trim();
            filtered = filtered.Where(entry =>
                entry.SearchText.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        return filtered
            .OrderBy(entry => entry.GameTitle, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Filename, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public IReadOnlyList<RomSetMemberDetail> GetSetMembers(long setId) =>
        _romSetRepository.GetMemberDetails(setId);

    public LibrarySummary Summarize(IReadOnlyList<PlatformLibraryEntry> entries)
    {
        var activeCount = entries.Count(entry => entry.Status == FileStatus.Active);
        var containerHashDuplicates = entries.Count(entry => entry.DuplicateKind == DuplicateKind.ContainerHash);
        var innerHashDuplicates = entries.Count(entry => entry.DuplicateKind == DuplicateKind.InnerHash);
        var similarFilenameDuplicates = entries.Count(entry => entry.DuplicateKind == DuplicateKind.SimilarFilename);

        return new LibrarySummary(
            TotalCount: entries.Count,
            ActiveCount: activeCount,
            ContainerHashDuplicateCount: containerHashDuplicates,
            InnerHashDuplicateCount: innerHashDuplicates,
            SimilarFilenameDuplicateCount: similarFilenameDuplicates);
    }

    private IReadOnlyList<PlatformLibraryEntry> BuildLibrary(
        IReadOnlyList<PlatformGameFile> files,
        IReadOnlyList<PlatformRomSet> romSets,
        bool includeMissing,
        bool applyDuplicateDetection = true)
    {
        var setContext = BuildSetContext(romSets, files);
        var primaryArchiveSha1ByFileId = LoadPrimaryArchiveSha1ByFileId(files);

        var entries = files
            .Where(platformFile => !setContext.HiddenMemberFileIds.Contains(platformFile.File.Id))
            .Select(platformFile => MapToEntry(platformFile, setContext, primaryArchiveSha1ByFileId))
            .ToList();

        if (applyDuplicateDetection)
        {
            DuplicateDetector.ApplyDuplicateFlags(entries);
        }

        return entries;
    }

    private LibrarySetContext BuildSetContext(
        IReadOnlyList<PlatformRomSet> romSets,
        IReadOnlyList<PlatformGameFile> files)
    {
        var fileById = files.ToDictionary(item => item.File.Id, item => item.File);
        var hiddenMemberFileIds = new HashSet<long>();
        var primarySetByFileId = new Dictionary<long, PlatformRomSet>();
        var memberDetailsBySetId = _romSetRepository.GetMemberDetailsBySetIds(
            romSets.Select(romSet => romSet.Id).ToList());

        foreach (var romSet in romSets)
        {
            primarySetByFileId[romSet.PrimaryFileId] = romSet;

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

    private IReadOnlyDictionary<long, string> LoadPrimaryArchiveSha1ByFileId(
        IReadOnlyList<PlatformGameFile> files)
    {
        var archiveContainerIds = files
            .Where(item => item.File.ContainerType is ContainerType.Zip or ContainerType.SevenZip)
            .Select(item => item.File.Id)
            .ToList();

        return _gameFileRepository.GetPrimaryArchiveEntrySha1ByContainerFileIds(archiveContainerIds);
    }

    private static PlatformLibraryEntry MapToEntry(
        PlatformGameFile platformGameFile,
        LibrarySetContext setContext,
        IReadOnlyDictionary<long, string> primaryArchiveSha1ByFileId)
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
        var containerSha1 = file.Sha1;
        var primaryInnerSha1 = ResolvePrimaryInnerSha1(file, primaryArchiveSha1ByFileId);
        var displaySha1 = containerSha1 ?? primaryInnerSha1;
        var searchParts = new List<string>
        {
            gameTitle,
            filename,
            absolutePath,
            displaySha1 ?? string.Empty,
            containerSha1 ?? string.Empty,
            primaryInnerSha1 ?? string.Empty,
            platformGameFile.CollectionName,
            platformGameFile.PlatformName ?? string.Empty
        };

        if (romSet is not null)
        {
            memberCount = romSet.Members.Count;
            if (romSet.SetType is RomSetType.CueBin or RomSetType.Folder or RomSetType.M3u)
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
                searchParts.Add(folderAbsolutePath);
            }

            if (setContext.MemberDetailsBySetId.TryGetValue(romSet.Id, out var members))
            {
                foreach (var member in members)
                {
                    searchParts.Add(member.Filename);
                    searchParts.Add(member.AbsolutePath);
                }
            }
        }

        return new PlatformLibraryEntry
        {
            FileId = file.Id,
            CollectionId = file.CollectionId,
            RomSetId = romSet?.Id,
            GameTitle = gameTitle,
            Filename = filename,
            SizeBytes = sizeBytes,
            AbsolutePath = folderAbsolutePath ?? absolutePath,
            FolderPath = folderAbsolutePath,
            Sha1 = displaySha1,
            ContainerSha1 = containerSha1,
            PrimaryInnerSha1 = primaryInnerSha1,
            ContainerType = file.ContainerType,
            Status = file.Status,
            CollectionName = platformGameFile.CollectionName,
            PlatformName = platformGameFile.PlatformName,
            PlatformId = file.PlatformId,
            ArchiveEntryCount = platformGameFile.ArchiveEntryCount,
            RomSetType = romSet?.SetType,
            RomSetSource = romSet?.Source,
            RomSetMemberCount = memberCount,
            SearchText = string.Join('\n', searchParts.Where(part => !string.IsNullOrWhiteSpace(part)))
        };
    }

    private static string? ResolvePrimaryInnerSha1(
        GameFile file,
        IReadOnlyDictionary<long, string> primaryArchiveSha1ByFileId)
    {
        if (file.ContainerType is ContainerType.Zip or ContainerType.SevenZip)
        {
            return primaryArchiveSha1ByFileId.GetValueOrDefault(file.Id);
        }

        return file.Sha1;
    }

    private static long? ResolveExcludeCollectionId(
        long? primaryCuratedCollectionId,
        long? primaryArchiveCollectionId,
        PrimaryCollectionTier uniqueExcludeTier) =>
        uniqueExcludeTier == PrimaryCollectionTier.Curated
            ? primaryCuratedCollectionId
            : primaryArchiveCollectionId;

    private sealed record LibrarySetContext(
        HashSet<long> HiddenMemberFileIds,
        Dictionary<long, PlatformRomSet> PrimarySetByFileId,
        Dictionary<long, GameFile> FileById,
        IReadOnlyDictionary<long, IReadOnlyList<RomSetMemberDetail>> MemberDetailsBySetId,
        Dictionary<long, PlatformGameFile> FileContextById);
}

public sealed record LibrarySummary(
    int TotalCount,
    int ActiveCount,
    int ContainerHashDuplicateCount,
    int InnerHashDuplicateCount,
    int SimilarFilenameDuplicateCount);

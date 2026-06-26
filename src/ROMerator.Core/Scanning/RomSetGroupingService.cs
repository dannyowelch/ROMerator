using ROMerator.Core.RomCollections;
using ROMerator.Data.Entities;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Scanning;

public sealed class RomSetGroupingService
{
    private readonly RomCollectionService _collectionService;
    private readonly IGameFileRepository _gameFileRepository;
    private readonly IRomSetRepository _romSetRepository;

    public RomSetGroupingService(
        RomCollectionService collectionService,
        IGameFileRepository gameFileRepository,
        IRomSetRepository romSetRepository)
    {
        _collectionService = collectionService;
        _gameFileRepository = gameFileRepository;
        _romSetRepository = romSetRepository;
    }

    public async Task<int> RebuildForCollectionPlatformAsync(
        long collectionId,
        long platformId,
        CancellationToken cancellationToken = default)
    {
        var collection = _collectionService.GetCollection(collectionId)
            ?? throw new InvalidOperationException($"Collection {collectionId} was not found.");

        var platformFiles = _gameFileRepository.GetByPlatformId(platformId, includeMissing: false)
            .Where(item => item.File.CollectionId == collectionId)
            .ToList();

        var folderRoots = _collectionService.GetPlatformFolders(collectionId)
            .Where(folder => folder.PlatformId == platformId)
            .ToDictionary(
                folder => folder.Id,
                folder => _collectionService.ResolvePlatformFolderAbsolutePath(collection, folder));

        var manualSets = _romSetRepository
            .GetByPlatformId(platformId)
            .Where(set => set.CollectionId == collectionId && set.Source == RomSetSource.Manual)
            .ToList();

        var reservedFileIds = manualSets
            .SelectMany(set => set.Members.Select(member => member.FileId))
            .ToHashSet();

        var pathIndex = platformFiles.ToDictionary(
            item => CollectionPathResolver.ResolveAbsolutePath(collection.RootPath, item.File.RelativePath),
            item => item.File,
            StringComparer.OrdinalIgnoreCase);

        var sets = new List<RomSetUpsert>();
        var claimedFileIds = new HashSet<long>(reservedFileIds);
        var claimedArchiveIds = new HashSet<long>();

        BuildLooseM3uSets(collection, platformFiles, folderRoots, pathIndex, sets, claimedFileIds);
        BuildFolderSets(collection, platformFiles, folderRoots, sets, claimedFileIds);
        BuildLooseCueSets(collection, platformFiles, folderRoots, pathIndex, sets, claimedFileIds);
        await BuildArchiveCueSetsAsync(platformFiles, collection, sets, claimedArchiveIds, cancellationToken);

        _romSetRepository.ReplaceAutoCollectionPlatformSets(collectionId, platformId, sets);
        return manualSets.Count + sets.Count;
    }

    private static void BuildLooseM3uSets(
        RomCollection collection,
        IReadOnlyList<PlatformGameFile> platformFiles,
        IReadOnlyDictionary<long, string> folderRoots,
        IReadOnlyDictionary<string, GameFile> pathIndex,
        ICollection<RomSetUpsert> sets,
        ISet<long> claimedFileIds)
    {
        foreach (var platformFile in platformFiles)
        {
            var m3uFile = platformFile.File;
            var m3uAbsolutePath = CollectionPathResolver.ResolveAbsolutePath(collection.RootPath, m3uFile.RelativePath);

            if (claimedFileIds.Contains(m3uFile.Id)
                || m3uFile.ContainerType != ContainerType.None
                || !IsM3uExtension(m3uFile.Extension)
                || !File.Exists(m3uAbsolutePath))
            {
                continue;
            }

            string m3uContent;
            try
            {
                m3uContent = File.ReadAllText(m3uAbsolutePath);
            }
            catch
            {
                continue;
            }

            var companions = ResolveLooseM3uCompanions(m3uFile, m3uAbsolutePath, m3uContent, pathIndex, claimedFileIds);
            if (companions.Count == 0)
            {
                continue;
            }

            folderRoots.TryGetValue(m3uFile.CollectionPlatformFolderId, out var scanRoot);
            var displayTitle = RomSetTitleResolver.ResolveLooseM3uSet(m3uFile, scanRoot, collection.RootPath);
            var members = new List<RomSetMemberUpsert>
            {
                new() { FileId = m3uFile.Id, Role = "primary" }
            };

            foreach (var companion in companions)
            {
                members.Add(new RomSetMemberUpsert { FileId = companion.Id, Role = "member" });
                claimedFileIds.Add(companion.Id);
            }

            claimedFileIds.Add(m3uFile.Id);

            sets.Add(new RomSetUpsert
            {
                SetType = RomSetType.M3u,
                PrimaryFileId = m3uFile.Id,
                DisplayTitle = displayTitle,
                Source = RomSetSource.Auto,
                Members = members
            });
        }
    }

    private static List<GameFile> ResolveLooseM3uCompanions(
        GameFile m3uFile,
        string m3uAbsolutePath,
        string m3uContent,
        IReadOnlyDictionary<string, GameFile> pathIndex,
        ISet<long> claimedFileIds)
    {
        var companions = new List<GameFile>();

        foreach (var referencedFile in M3uPlaylistParser.ParseReferencedFiles(m3uContent))
        {
            var companionPath = M3uPlaylistParser.ResolveCompanionPath(m3uAbsolutePath, referencedFile);
            if (!pathIndex.TryGetValue(companionPath, out var companion)
                || companion.Id == m3uFile.Id
                || claimedFileIds.Contains(companion.Id))
            {
                continue;
            }

            companions.Add(companion);
        }

        return companions;
    }

    private static void BuildFolderSets(
        RomCollection collection,
        IReadOnlyList<PlatformGameFile> platformFiles,
        IReadOnlyDictionary<long, string> folderRoots,
        ICollection<RomSetUpsert> sets,
        ISet<long> claimedFileIds)
    {
        foreach (var candidate in FolderSetDetector.Detect(collection, platformFiles, folderRoots, claimedFileIds))
        {
            if (candidate.MemberFiles.Any(file => claimedFileIds.Contains(file.Id)))
            {
                continue;
            }

            var members = candidate.MemberFiles
                .Select(file => new RomSetMemberUpsert
                {
                    FileId = file.Id,
                    Role = file.Id == candidate.PrimaryFile.Id ? "primary" : "member"
                })
                .ToList();

            sets.Add(new RomSetUpsert
            {
                SetType = RomSetType.Folder,
                PrimaryFileId = candidate.PrimaryFile.Id,
                DisplayTitle = candidate.DisplayTitle,
                FolderPath = candidate.FolderRelativePath,
                Source = RomSetSource.Auto,
                Members = members
            });

            foreach (var file in candidate.MemberFiles)
            {
                claimedFileIds.Add(file.Id);
            }
        }
    }

    private static void BuildLooseCueSets(
        RomCollection collection,
        IReadOnlyList<PlatformGameFile> platformFiles,
        IReadOnlyDictionary<long, string> folderRoots,
        IReadOnlyDictionary<string, GameFile> pathIndex,
        ICollection<RomSetUpsert> sets,
        ISet<long> claimedFileIds)
    {
        foreach (var platformFile in platformFiles)
        {
            var cueFile = platformFile.File;
            var cueAbsolutePath = CollectionPathResolver.ResolveAbsolutePath(collection.RootPath, cueFile.RelativePath);

            if (claimedFileIds.Contains(cueFile.Id)
                || cueFile.ContainerType != ContainerType.None
                || !IsCueExtension(cueFile.Extension)
                || !File.Exists(cueAbsolutePath))
            {
                continue;
            }

            string cueContent;
            try
            {
                cueContent = File.ReadAllText(cueAbsolutePath);
            }
            catch
            {
                continue;
            }

            var companions = ResolveLooseCompanions(cueFile, cueAbsolutePath, cueContent, pathIndex, claimedFileIds);
            if (companions.Count == 0)
            {
                continue;
            }

            folderRoots.TryGetValue(cueFile.CollectionPlatformFolderId, out var scanRoot);
            var displayTitle = RomSetTitleResolver.ResolveLooseCueSet(cueFile, scanRoot, collection.RootPath);
            var members = new List<RomSetMemberUpsert>
            {
                new() { FileId = cueFile.Id, Role = "primary" }
            };

            foreach (var companion in companions)
            {
                members.Add(new RomSetMemberUpsert { FileId = companion.Id, Role = "companion" });
                claimedFileIds.Add(companion.Id);
            }

            claimedFileIds.Add(cueFile.Id);

            sets.Add(new RomSetUpsert
            {
                SetType = RomSetType.CueBin,
                PrimaryFileId = cueFile.Id,
                DisplayTitle = displayTitle,
                Source = RomSetSource.Auto,
                Members = members
            });
        }
    }

    private static List<GameFile> ResolveLooseCompanions(
        GameFile cueFile,
        string cueAbsolutePath,
        string cueContent,
        IReadOnlyDictionary<string, GameFile> pathIndex,
        ISet<long> claimedFileIds)
    {
        var companions = new List<GameFile>();

        foreach (var referencedFile in CueSheetParser.ParseReferencedFiles(cueContent))
        {
            var companionPath = CueSheetParser.ResolveCompanionPath(cueAbsolutePath, referencedFile);
            if (!pathIndex.TryGetValue(companionPath, out var companion)
                || companion.Id == cueFile.Id
                || claimedFileIds.Contains(companion.Id))
            {
                continue;
            }

            companions.Add(companion);
        }

        return companions;
    }

    private async Task BuildArchiveCueSetsAsync(
        IReadOnlyList<PlatformGameFile> platformFiles,
        RomCollection collection,
        ICollection<RomSetUpsert> sets,
        ISet<long> claimedArchiveIds,
        CancellationToken cancellationToken)
    {
        foreach (var platformFile in platformFiles)
        {
            var container = platformFile.File;
            if (container.ContainerType is not (ContainerType.Zip or ContainerType.SevenZip)
                || claimedArchiveIds.Contains(container.Id))
            {
                continue;
            }

            var containerAbsolutePath = CollectionPathResolver.ResolveAbsolutePath(
                collection.RootPath,
                container.RelativePath);

            var archiveEntries = _gameFileRepository.GetArchiveEntries(container.Id);
            var cueEntries = archiveEntries
                .Where(entry => IsCueExtension(Path.GetExtension(entry.InnerPath)))
                .ToList();

            foreach (var cueEntry in cueEntries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var cueContent = await ArchiveCueReader.TryReadCueContentAsync(
                    containerAbsolutePath,
                    cueEntry.InnerPath,
                    cancellationToken);

                if (string.IsNullOrWhiteSpace(cueContent))
                {
                    continue;
                }

                if (!HasArchiveCompanions(cueEntry.InnerPath, cueContent, archiveEntries))
                {
                    continue;
                }

                var displayTitle = RomSetTitleResolver.ResolveArchiveCueSet(container.Filename, cueEntry.InnerPath);
                sets.Add(new RomSetUpsert
                {
                    SetType = RomSetType.Archive,
                    PrimaryFileId = container.Id,
                    DisplayTitle = displayTitle,
                    Source = RomSetSource.Auto,
                    Members =
                    [
                        new RomSetMemberUpsert { FileId = container.Id, Role = "primary" }
                    ]
                });

                claimedArchiveIds.Add(container.Id);
                break;
            }
        }
    }

    private static bool HasArchiveCompanions(
        string cueInnerPath,
        string cueContent,
        IReadOnlyList<ArchiveEntry> archiveEntries)
    {
        var entryPaths = archiveEntries
            .Select(entry => entry.InnerPath.Replace('\\', '/'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var referencedFile in CueSheetParser.ParseReferencedFiles(cueContent))
        {
            var companionPath = CueSheetParser.ResolveArchiveCompanionPath(cueInnerPath, referencedFile);
            if (entryPaths.Contains(companionPath))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCueExtension(string? extension) =>
        string.Equals(extension, ".cue", StringComparison.OrdinalIgnoreCase);

    private static bool IsM3uExtension(string? extension) =>
        string.Equals(extension, ".m3u", StringComparison.OrdinalIgnoreCase);
}

using ROMerator.Core.ScanLocations;
using ROMerator.Data.Entities;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Scanning;

public sealed class RomSetGroupingService
{
    private readonly ScanLocationService _scanLocationService;
    private readonly IGameFileRepository _gameFileRepository;
    private readonly IRomSetRepository _romSetRepository;

    public RomSetGroupingService(
        ScanLocationService scanLocationService,
        IGameFileRepository gameFileRepository,
        IRomSetRepository romSetRepository)
    {
        _scanLocationService = scanLocationService;
        _gameFileRepository = gameFileRepository;
        _romSetRepository = romSetRepository;
    }

    public async Task<int> RebuildForPlatformAsync(long platformId, CancellationToken cancellationToken = default)
    {
        var platformFiles = _gameFileRepository.GetByPlatformId(platformId, includeMissing: false);
        var scanLocationPaths = _scanLocationService
            .GetScanLocations(platformId)
            .ToDictionary(location => location.Id, location => location.Path);

        var manualSets = _romSetRepository
            .GetByPlatformId(platformId)
            .Where(set => set.Source == RomSetSource.Manual)
            .ToList();

        var reservedFileIds = manualSets
            .SelectMany(set => set.Members.Select(member => member.FileId))
            .ToHashSet();

        var pathIndex = platformFiles.ToDictionary(
            item => item.File.AbsolutePath,
            item => item.File,
            StringComparer.OrdinalIgnoreCase);

        var sets = new List<RomSetUpsert>();
        var claimedFileIds = new HashSet<long>(reservedFileIds);
        var claimedArchiveIds = new HashSet<long>();

        BuildFolderSets(platformFiles, scanLocationPaths, sets, claimedFileIds);
        BuildLooseCueSets(platformFiles, scanLocationPaths, pathIndex, sets, claimedFileIds);
        await BuildArchiveCueSetsAsync(
            platformFiles,
            sets,
            claimedArchiveIds,
            cancellationToken);

        _romSetRepository.ReplaceAutoPlatformSets(platformId, sets);
        return manualSets.Count + sets.Count;
    }

    private static void BuildFolderSets(
        IReadOnlyList<PlatformGameFile> platformFiles,
        IReadOnlyDictionary<long, string> scanLocationPaths,
        ICollection<RomSetUpsert> sets,
        ISet<long> claimedFileIds)
    {
        foreach (var candidate in FolderSetDetector.Detect(platformFiles, scanLocationPaths, claimedFileIds))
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
                FolderPath = candidate.FolderPath,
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
        IReadOnlyList<PlatformGameFile> platformFiles,
        IReadOnlyDictionary<long, string> scanLocationPaths,
        IReadOnlyDictionary<string, GameFile> pathIndex,
        ICollection<RomSetUpsert> sets,
        ISet<long> claimedFileIds)
    {
        foreach (var platformFile in platformFiles)
        {
            var cueFile = platformFile.File;
            if (claimedFileIds.Contains(cueFile.Id)
                || cueFile.ContainerType != ContainerType.None
                || !IsCueExtension(cueFile.Extension)
                || !File.Exists(cueFile.AbsolutePath))
            {
                continue;
            }

            string cueContent;
            try
            {
                cueContent = File.ReadAllText(cueFile.AbsolutePath);
            }
            catch
            {
                continue;
            }

            var companions = ResolveLooseCompanions(cueFile, cueContent, pathIndex, claimedFileIds);
            if (companions.Count == 0)
            {
                continue;
            }

            scanLocationPaths.TryGetValue(cueFile.ScanLocationId ?? 0, out var scanLocationPath);
            var displayTitle = RomSetTitleResolver.ResolveLooseCueSet(cueFile, scanLocationPath);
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
        string cueContent,
        IReadOnlyDictionary<string, GameFile> pathIndex,
        ISet<long> claimedFileIds)
    {
        var companions = new List<GameFile>();

        foreach (var referencedFile in CueSheetParser.ParseReferencedFiles(cueContent))
        {
            var companionPath = CueSheetParser.ResolveCompanionPath(cueFile.AbsolutePath, referencedFile);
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

            var archiveEntries = _gameFileRepository.GetArchiveEntries(container.Id);
            var cueEntries = archiveEntries
                .Where(entry => IsCueExtension(Path.GetExtension(entry.InnerPath)))
                .ToList();

            foreach (var cueEntry in cueEntries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var cueContent = await ArchiveCueReader.TryReadCueContentAsync(
                    container.AbsolutePath,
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
}

using ROMerator.Core.Hashing;
using ROMerator.Core.Options;
using ROMerator.Core.Platforms;
using ROMerator.Core.RomCollections;
using ROMerator.Data.Entities;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Scanning;

public sealed class ScanService : IScanService
{
    private readonly PlatformService _platformService;
    private readonly RomCollectionService _collectionService;
    private readonly IGameFileRepository _gameFileRepository;
    private readonly RomSetGroupingService _romSetGroupingService;
    private readonly GlobalOptionsService _globalOptionsService;

    public ScanService(
        PlatformService platformService,
        RomCollectionService collectionService,
        IGameFileRepository gameFileRepository,
        RomSetGroupingService romSetGroupingService,
        GlobalOptionsService globalOptionsService)
    {
        _platformService = platformService;
        _collectionService = collectionService;
        _gameFileRepository = gameFileRepository;
        _romSetGroupingService = romSetGroupingService;
        _globalOptionsService = globalOptionsService;
    }

    public async Task<ScanResult> ScanCollectionAsync(
        long collectionId,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var collection = _collectionService.GetCollection(collectionId)
            ?? throw new InvalidOperationException($"Collection {collectionId} was not found.");

        var folders = _collectionService.GetPlatformFolders(collectionId)
            .Where(folder => folder.Enabled)
            .ToList();

        if (folders.Count == 0)
        {
            throw new InvalidOperationException("No enabled platform folders are configured for this collection.");
        }

        var result = new ScanAccumulator();
        var hashingOptions = _globalOptionsService.GetOptions();
        var skipHashExtensions = SkipHashExtensionsParser.Parse(hashingOptions.SkipHashExtensions);
        Report(progress, ScanPhase.Starting, collection.Name, null, result);

        foreach (var folder in folders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ScanPlatformFolderAsync(collection, folder, hashingOptions, skipHashExtensions, result, progress, cancellationToken);
        }

        var platformIds = folders.Select(folder => folder.PlatformId).Distinct();
        foreach (var platformId in platformIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Report(progress, ScanPhase.GroupingSets, null, null, result);
            result.RomSetsGrouped += await _romSetGroupingService.RebuildForCollectionPlatformAsync(
                collectionId,
                platformId,
                cancellationToken);
        }

        _collectionService.TouchLastScanned(collectionId);
        Report(progress, ScanPhase.Completed, collection.Name, null, result);
        return result.ToResult(wasCancelled: false);
    }

    public async Task<ScanResult> ScanPlatformAsync(
        long platformId,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var platform = _platformService.GetPlatform(platformId)
            ?? throw new InvalidOperationException($"Platform {platformId} was not found.");

        var folders = _collectionService.GetEnabledFoldersForPlatform(platformId);
        if (folders.Count == 0)
        {
            throw new InvalidOperationException("No enabled collection folders are configured for this platform.");
        }

        var result = new ScanAccumulator();
        var hashingOptions = _globalOptionsService.GetOptions();
        var skipHashExtensions = SkipHashExtensionsParser.Parse(hashingOptions.SkipHashExtensions);
        Report(progress, ScanPhase.Starting, platform.Name, null, result);

        var collectionIds = new HashSet<long>();
        foreach (var folder in folders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var collection = _collectionService.GetCollection(folder.CollectionId)
                ?? throw new InvalidOperationException($"Collection {folder.CollectionId} was not found.");

            await ScanPlatformFolderAsync(collection, folder, hashingOptions, skipHashExtensions, result, progress, cancellationToken);
            collectionIds.Add(folder.CollectionId);
        }

        foreach (var collectionId in collectionIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Report(progress, ScanPhase.GroupingSets, platform.Name, null, result);
            result.RomSetsGrouped += await _romSetGroupingService.RebuildForCollectionPlatformAsync(
                collectionId,
                platformId,
                cancellationToken);
        }

        Report(progress, ScanPhase.Completed, platform.Name, null, result);
        return result.ToResult(wasCancelled: false);
    }

    public async Task<ScanResult> ScanAllCollectionsAsync(
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var collections = _collectionService.GetAllCollections()
            .Where(collection => collection.Enabled)
            .ToList();

        var aggregate = new ScanAccumulator();
        Report(progress, ScanPhase.Starting, "All collections", null, aggregate);

        foreach (var collection in collections)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var collectionResult = await ScanCollectionAsync(collection.Id, progress, cancellationToken);
            aggregate.Merge(collectionResult);
        }

        Report(progress, ScanPhase.Completed, "All collections", null, aggregate);
        return aggregate.ToResult(wasCancelled: false);
    }

    private async Task ScanPlatformFolderAsync(
        RomCollection collection,
        CollectionPlatformFolder folder,
        GlobalOptions hashingOptions,
        HashSet<string> skipHashExtensions,
        ScanAccumulator result,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        var folderAbsolutePath = _collectionService.ResolvePlatformFolderAbsolutePath(collection, folder);
        var locationLabel = FormatFolderLabel(collection, folder);
        Report(progress, ScanPhase.ScanningLocation, null, locationLabel, result);

        if (!Directory.Exists(folderAbsolutePath))
        {
            result.LocationsSkippedOffline++;
            Report(progress, ScanPhase.LocationUnavailable, null, locationLabel, result);
            return;
        }

        var seenRelativePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var filePath in DirectoryEnumerator.EnumerateCandidateFiles(folderAbsolutePath))
        {
            cancellationToken.ThrowIfCancellationRequested();
            result.FilesDiscovered++;

            try
            {
                var absolutePath = Path.GetFullPath(filePath);
                var relativePath = CollectionPathResolver.ToRelativePath(collection.RootPath, absolutePath);
                seenRelativePaths.Add(relativePath);

                Report(progress, ScanPhase.Hashing, absolutePath, locationLabel, result);

                if (RomExtensionFilter.IsArchive(absolutePath))
                {
                    await ProcessArchiveAsync(
                        collection,
                        folder,
                        relativePath,
                        absolutePath,
                        hashingOptions,
                        skipHashExtensions,
                        result,
                        cancellationToken);
                }
                else
                {
                    await ProcessLooseFileAsync(
                        collection,
                        folder,
                        relativePath,
                        absolutePath,
                        ContainerType.None,
                        hashingOptions,
                        skipHashExtensions,
                        result,
                        cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                result.Errors++;
            }
        }

        result.FilesMarkedMissing += _gameFileRepository.MarkMissing(
            collection.Id,
            folder.Id,
            seenRelativePaths);
        Report(progress, ScanPhase.ScanningLocation, null, locationLabel, result);
    }

    private async Task ProcessLooseFileAsync(
        RomCollection collection,
        CollectionPlatformFolder folder,
        string relativePath,
        string absolutePath,
        ContainerType containerType,
        GlobalOptions hashingOptions,
        HashSet<string> skipHashExtensions,
        ScanAccumulator result,
        CancellationToken cancellationToken)
    {
        var fileInfo = new FileInfo(absolutePath);
        string? sha1 = null;

        if (hashingOptions.ShouldHash(fileInfo.Length, fileInfo.Extension, skipHashExtensions))
        {
            try
            {
                sha1 = await FileHasher.ComputeSha1HexAsync(absolutePath, cancellationToken);
            }
            catch
            {
                result.Errors++;
            }
        }

        var upsert = BuildUpsert(collection, folder, relativePath, fileInfo, containerType, sha1);
        ApplyUpsert(upsert, result);
    }

    private async Task ProcessArchiveAsync(
        RomCollection collection,
        CollectionPlatformFolder folder,
        string relativePath,
        string absolutePath,
        GlobalOptions hashingOptions,
        HashSet<string> skipHashExtensions,
        ScanAccumulator result,
        CancellationToken cancellationToken)
    {
        var fileInfo = new FileInfo(absolutePath);
        var containerType = absolutePath.EndsWith(".7z", StringComparison.OrdinalIgnoreCase)
            ? ContainerType.SevenZip
            : ContainerType.Zip;

        string? containerSha1 = null;
        if (hashingOptions.ShouldHash(fileInfo.Length, fileInfo.Extension, skipHashExtensions))
        {
            try
            {
                containerSha1 = await FileHasher.ComputeSha1HexAsync(absolutePath, cancellationToken);
            }
            catch
            {
                result.Errors++;
            }
        }

        var upsert = BuildUpsert(collection, folder, relativePath, fileInfo, containerType, containerSha1);
        var outcome = ApplyUpsert(upsert, result);

        IReadOnlyList<ArchiveEntryScanResult> entries;
        try
        {
            entries = await ArchiveScanner.ScanArchiveAsync(
                absolutePath,
                cancellationToken,
                (size, innerPath) => hashingOptions.ShouldHash(
                    size,
                    Path.GetExtension(innerPath),
                    skipHashExtensions));
        }
        catch
        {
            result.Errors++;
            return;
        }

        result.ArchiveEntriesFound += entries.Count;
        _gameFileRepository.ReplaceArchiveEntries(
            outcome.FileId,
            entries.Select(entry => new ArchiveEntryUpsert
            {
                InnerPath = entry.InnerPath,
                Size = entry.Size,
                Sha1 = entry.Sha1
            }).ToList());
    }

    private GameFileUpsertOutcome ApplyUpsert(GameFileUpsert upsert, ScanAccumulator result)
    {
        var outcome = _gameFileRepository.Upsert(upsert);
        result.FilesProcessed++;

        switch (outcome.Result)
        {
            case GameFileUpsertResult.Inserted:
                result.FilesAdded++;
                break;
            case GameFileUpsertResult.Updated:
                result.FilesUpdated++;
                break;
            case GameFileUpsertResult.Unchanged:
                result.FilesUnchanged++;
                break;
        }

        return outcome;
    }

    private static GameFileUpsert BuildUpsert(
        RomCollection collection,
        CollectionPlatformFolder folder,
        string relativePath,
        FileInfo fileInfo,
        ContainerType containerType,
        string? sha1)
    {
        return new GameFileUpsert
        {
            CollectionId = collection.Id,
            PlatformId = folder.PlatformId,
            CollectionPlatformFolderId = folder.Id,
            RelativePath = CollectionPathResolver.NormalizeRelativePath(relativePath),
            Filename = fileInfo.Name,
            Extension = fileInfo.Extension,
            Size = fileInfo.Length,
            MtimeUtc = fileInfo.LastWriteTimeUtc,
            Sha1 = sha1,
            ContainerType = containerType
        };
    }

    private static string FormatFolderLabel(RomCollection collection, CollectionPlatformFolder folder) =>
        string.IsNullOrWhiteSpace(collection.Description)
            ? $"{collection.Name} / {folder.RelativeFolderPath}"
            : $"{collection.Name} ({collection.Description}) / {folder.RelativeFolderPath}";

    private static void Report(
        IProgress<ScanProgress>? progress,
        ScanPhase phase,
        string? currentPath,
        string? scanLocationPath,
        ScanAccumulator result)
    {
        progress?.Report(new ScanProgress
        {
            Phase = phase,
            CurrentPath = currentPath,
            ScanLocationPath = scanLocationPath,
            FilesProcessed = result.FilesProcessed,
            FilesAdded = result.FilesAdded,
            FilesUpdated = result.FilesUpdated,
            ArchiveEntriesFound = result.ArchiveEntriesFound,
            FilesMarkedMissing = result.FilesMarkedMissing,
            LocationsSkippedOffline = result.LocationsSkippedOffline,
            RomSetsGrouped = result.RomSetsGrouped,
            Errors = result.Errors
        });
    }

    private sealed class ScanAccumulator
    {
        public int FilesDiscovered { get; set; }

        public int FilesProcessed { get; set; }

        public int FilesAdded { get; set; }

        public int FilesUpdated { get; set; }

        public int FilesUnchanged { get; set; }

        public int ArchiveEntriesFound { get; set; }

        public int FilesMarkedMissing { get; set; }

        public int LocationsSkippedOffline { get; set; }

        public int RomSetsGrouped { get; set; }

        public int Errors { get; set; }

        public void Merge(ScanResult result)
        {
            FilesDiscovered += result.FilesDiscovered;
            FilesAdded += result.FilesAdded;
            FilesUpdated += result.FilesUpdated;
            FilesUnchanged += result.FilesUnchanged;
            ArchiveEntriesFound += result.ArchiveEntriesFound;
            FilesMarkedMissing += result.FilesMarkedMissing;
            LocationsSkippedOffline += result.LocationsSkippedOffline;
            RomSetsGrouped += result.RomSetsGrouped;
            Errors += result.Errors;
        }

        public ScanResult ToResult(bool wasCancelled) => new()
        {
            FilesDiscovered = FilesDiscovered,
            FilesAdded = FilesAdded,
            FilesUpdated = FilesUpdated,
            FilesUnchanged = FilesUnchanged,
            ArchiveEntriesFound = ArchiveEntriesFound,
            FilesMarkedMissing = FilesMarkedMissing,
            LocationsSkippedOffline = LocationsSkippedOffline,
            RomSetsGrouped = RomSetsGrouped,
            Errors = Errors,
            WasCancelled = wasCancelled
        };
    }
}

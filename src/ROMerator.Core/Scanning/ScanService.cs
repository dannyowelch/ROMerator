using System.Collections.Concurrent;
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

        var platform = _platformService.GetPlatform(folder.PlatformId);
        var systemInfoPaths = ResolveSystemInfoPaths(
            platform,
            folderAbsolutePath,
            hashingOptions.UseSystemInfoScanExtensions);

        var extensionFilter = PlatformSettingsService.CreateFilter(platform, systemInfoPaths);
        var filePaths = DirectoryEnumerator.EnumerateCandidateFiles(folderAbsolutePath, extensionFilter).ToList();
        var seenRelativePaths = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        var parallelism = hashingOptions.ResolveScanParallelism();

        await Parallel.ForEachAsync(
            filePaths,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = parallelism,
                CancellationToken = cancellationToken
            },
            async (filePath, parallelCancellationToken) =>
            {
                parallelCancellationToken.ThrowIfCancellationRequested();
                result.IncrementFilesDiscovered();

                try
                {
                    var absolutePath = Path.GetFullPath(filePath);
                    var relativePath = CollectionPathResolver.ToRelativePath(collection.RootPath, absolutePath);
                    seenRelativePaths.TryAdd(relativePath, 0);

                    Report(progress, ScanPhase.Hashing, absolutePath, locationLabel, result);

                    if (extensionFilter.IsArchive(absolutePath))
                    {
                        await ProcessArchiveAsync(
                            collection,
                            folder,
                            relativePath,
                            absolutePath,
                            hashingOptions,
                            skipHashExtensions,
                            extensionFilter,
                            result,
                            parallelCancellationToken);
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
                            parallelCancellationToken);
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch
                {
                    result.IncrementErrors();
                }
            });

        result.FilesMarkedMissing += _gameFileRepository.MarkMissing(
            collection.Id,
            folder.Id,
            seenRelativePaths.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase));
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
        var normalizedRelativePath = CollectionPathResolver.NormalizeRelativePath(relativePath);
        var existing = _gameFileRepository.GetByRelativePath(collection.Id, normalizedRelativePath);
        var sha1 = await ResolveSha1Async(
            existing,
            fileInfo,
            containerType,
            hashingOptions,
            skipHashExtensions,
            absolutePath,
            result,
            cancellationToken);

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
        RomExtensionFilter extensionFilter,
        ScanAccumulator result,
        CancellationToken cancellationToken)
    {
        var fileInfo = new FileInfo(absolutePath);
        var normalizedRelativePath = CollectionPathResolver.NormalizeRelativePath(relativePath);
        var existing = _gameFileRepository.GetByRelativePath(collection.Id, normalizedRelativePath);
        var containerType = absolutePath.EndsWith(".7z", StringComparison.OrdinalIgnoreCase)
            ? ContainerType.SevenZip
            : ContainerType.Zip;

        if (TryGetUnchangedArchive(existing, fileInfo, containerType, hashingOptions, skipHashExtensions, out var cachedEntryCount))
        {
            var upsert = BuildUpsert(collection, folder, relativePath, fileInfo, containerType, existing!.Sha1);
            ApplyUpsert(upsert, result);
            result.AddArchiveEntriesFound(cachedEntryCount);
            return;
        }

        string? containerSha1 = null;
        if (!hashingOptions.SkipHashForArchiveContainers)
        {
            containerSha1 = await ResolveSha1Async(
                existing,
                fileInfo,
                containerType,
                hashingOptions,
                skipHashExtensions,
                absolutePath,
                result,
                cancellationToken);
        }
        else if (TryReuseExistingSha1(existing, fileInfo, containerType, hashingOptions, skipHashExtensions, out var reusedSha1))
        {
            containerSha1 = reusedSha1;
        }

        var upsertOutcome = ApplyUpsert(
            BuildUpsert(collection, folder, relativePath, fileInfo, containerType, containerSha1),
            result);

        IReadOnlyList<ArchiveEntryScanResult> entries;
        try
        {
            entries = await ArchiveScanner.ScanArchiveAsync(
                absolutePath,
                cancellationToken,
                (size, _) => hashingOptions.ShouldHashArchiveInnerEntry(size),
                extensionFilter);
        }
        catch
        {
            result.IncrementErrors();
            return;
        }

        result.AddArchiveEntriesFound(entries.Count);
        _gameFileRepository.ReplaceArchiveEntries(
            upsertOutcome.FileId,
            entries.Select(entry => new ArchiveEntryUpsert
            {
                InnerPath = entry.InnerPath,
                Size = entry.Size,
                Sha1 = entry.Sha1
            }).ToList());
    }

    private static async Task<string?> ResolveSha1Async(
        GameFile? existing,
        FileInfo fileInfo,
        ContainerType containerType,
        GlobalOptions hashingOptions,
        HashSet<string> skipHashExtensions,
        string absolutePath,
        ScanAccumulator result,
        CancellationToken cancellationToken)
    {
        if (TryReuseExistingSha1(existing, fileInfo, containerType, hashingOptions, skipHashExtensions, out var reusedSha1))
        {
            return reusedSha1;
        }

        if (!hashingOptions.ShouldHash(fileInfo.Length, fileInfo.Extension, skipHashExtensions))
        {
            return null;
        }

        try
        {
            return await FileHasher.ComputeSha1HexAsync(absolutePath, cancellationToken);
        }
        catch
        {
            result.IncrementErrors();
            return null;
        }
    }

    private static bool TryReuseExistingSha1(
        GameFile? existing,
        FileInfo fileInfo,
        ContainerType containerType,
        GlobalOptions hashingOptions,
        HashSet<string> skipHashExtensions,
        out string? sha1)
    {
        sha1 = null;
        if (existing is null || !MetadataMatches(existing, fileInfo, containerType))
        {
            return false;
        }

        if (hashingOptions.ShouldHash(fileInfo.Length, fileInfo.Extension, skipHashExtensions)
            && string.IsNullOrEmpty(existing.Sha1))
        {
            return false;
        }

        sha1 = existing.Sha1;
        return true;
    }

    private bool TryGetUnchangedArchive(
        GameFile? existing,
        FileInfo fileInfo,
        ContainerType containerType,
        GlobalOptions hashingOptions,
        HashSet<string> skipHashExtensions,
        out int cachedEntryCount)
    {
        cachedEntryCount = 0;
        if (existing is null || !MetadataMatches(existing, fileInfo, containerType))
        {
            return false;
        }

        if (!hashingOptions.SkipHashForArchiveContainers
            && hashingOptions.ShouldHash(fileInfo.Length, fileInfo.Extension, skipHashExtensions)
            && string.IsNullOrEmpty(existing.Sha1))
        {
            return false;
        }

        var entries = _gameFileRepository.GetArchiveEntries(existing.Id);
        if (entries.Count == 0)
        {
            return false;
        }

        if (entries.Any(entry =>
                entry.Sha1 is null
                && hashingOptions.ShouldHashArchiveInnerEntry(entry.Size)))
        {
            return false;
        }

        cachedEntryCount = entries.Count;
        return true;
    }

    private static bool MetadataMatches(GameFile existing, FileInfo fileInfo, ContainerType containerType) =>
        existing.Size == fileInfo.Length
        && MtimeUtcEquals(existing.MtimeUtc, fileInfo.LastWriteTimeUtc)
        && existing.ContainerType == containerType;

    private static bool MtimeUtcEquals(DateTime left, DateTime right) =>
        left.ToUniversalTime().Ticks == right.ToUniversalTime().Ticks;

    private GameFileUpsertOutcome ApplyUpsert(GameFileUpsert upsert, ScanAccumulator result)
    {
        var outcome = _gameFileRepository.Upsert(upsert);
        result.RecordUpsert(outcome.Result);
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

    private IReadOnlyList<string>? ResolveSystemInfoPaths(
        Platform? platform,
        string folderAbsolutePath,
        bool useSystemInfoScanExtensions)
    {
        if (!useSystemInfoScanExtensions || platform is null || PlatformSettingsService.HasCustomScanExtensions(platform))
        {
            return null;
        }

        var currentSystemInfoPath = Path.Combine(folderAbsolutePath, "systeminfo.txt");
        if (File.Exists(currentSystemInfoPath))
        {
            return [currentSystemInfoPath];
        }

        var paths = new List<string>();
        foreach (var mappedFolder in _collectionService.GetFoldersForPlatform(platform.Id))
        {
            var mappedCollection = _collectionService.GetCollection(mappedFolder.CollectionId);
            if (mappedCollection is null)
            {
                continue;
            }

            var mappedFolderPath = _collectionService.ResolvePlatformFolderAbsolutePath(mappedCollection, mappedFolder);
            var systemInfoPath = Path.Combine(mappedFolderPath, "systeminfo.txt");
            if (File.Exists(systemInfoPath))
            {
                paths.Add(systemInfoPath);
            }
        }

        return paths.Count > 0 ? paths : null;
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
        private int _filesDiscovered;
        private int _filesProcessed;
        private int _filesAdded;
        private int _filesUpdated;
        private int _filesUnchanged;
        private int _archiveEntriesFound;
        private int _errors;

        public int FilesDiscovered => _filesDiscovered;

        public int FilesProcessed => _filesProcessed;

        public int FilesAdded => _filesAdded;

        public int FilesUpdated => _filesUpdated;

        public int FilesUnchanged => _filesUnchanged;

        public int ArchiveEntriesFound => _archiveEntriesFound;

        public int FilesMarkedMissing { get; set; }

        public int LocationsSkippedOffline { get; set; }

        public int RomSetsGrouped { get; set; }

        public int Errors => _errors;

        public void IncrementFilesDiscovered() => Interlocked.Increment(ref _filesDiscovered);

        public void IncrementErrors() => Interlocked.Increment(ref _errors);

        public void AddArchiveEntriesFound(int count) =>
            Interlocked.Add(ref _archiveEntriesFound, count);

        public void RecordUpsert(GameFileUpsertResult result)
        {
            Interlocked.Increment(ref _filesProcessed);

            switch (result)
            {
                case GameFileUpsertResult.Inserted:
                    Interlocked.Increment(ref _filesAdded);
                    break;
                case GameFileUpsertResult.Updated:
                    Interlocked.Increment(ref _filesUpdated);
                    break;
                case GameFileUpsertResult.Unchanged:
                    Interlocked.Increment(ref _filesUnchanged);
                    break;
            }
        }

        public void Merge(ScanResult result)
        {
            Interlocked.Add(ref _filesDiscovered, result.FilesDiscovered);
            Interlocked.Add(ref _filesAdded, result.FilesAdded);
            Interlocked.Add(ref _filesUpdated, result.FilesUpdated);
            Interlocked.Add(ref _filesUnchanged, result.FilesUnchanged);
            Interlocked.Add(ref _archiveEntriesFound, result.ArchiveEntriesFound);
            FilesMarkedMissing += result.FilesMarkedMissing;
            LocationsSkippedOffline += result.LocationsSkippedOffline;
            RomSetsGrouped += result.RomSetsGrouped;
            Interlocked.Add(ref _errors, result.Errors);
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

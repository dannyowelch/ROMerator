using ROMerator.Core.Hashing;
using ROMerator.Core.Platforms;
using ROMerator.Core.ScanLocations;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Scanning;

public sealed class ScanService : IScanService
{
    private readonly PlatformService _platformService;
    private readonly ScanLocationService _scanLocationService;
    private readonly IGameFileRepository _gameFileRepository;
    private readonly RomSetGroupingService _romSetGroupingService;

    public ScanService(
        PlatformService platformService,
        ScanLocationService scanLocationService,
        IGameFileRepository gameFileRepository,
        RomSetGroupingService romSetGroupingService)
    {
        _platformService = platformService;
        _scanLocationService = scanLocationService;
        _gameFileRepository = gameFileRepository;
        _romSetGroupingService = romSetGroupingService;
    }

    public async Task<ScanResult> ScanPlatformAsync(
        long platformId,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var platform = _platformService.GetPlatform(platformId)
            ?? throw new InvalidOperationException($"Platform {platformId} was not found.");

        var scanLocations = _scanLocationService
            .GetScanLocations(platformId)
            .Where(location => location.Enabled)
            .ToList();

        if (scanLocations.Count == 0)
        {
            throw new InvalidOperationException("No enabled scan folders are configured for this platform.");
        }

        var result = new ScanAccumulator();
        Report(progress, ScanPhase.Starting, platform.Name, null, result);

        foreach (var scanLocation in scanLocations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ScanLocationAsync(platformId, scanLocation, result, progress, cancellationToken);
        }

        Report(progress, ScanPhase.GroupingSets, platform.Name, null, result);
        result.RomSetsGrouped = await _romSetGroupingService.RebuildForPlatformAsync(platformId, cancellationToken);

        Report(progress, ScanPhase.Completed, platform.Name, null, result);
        return result.ToResult(wasCancelled: false);
    }

    private async Task ScanLocationAsync(
        long platformId,
        Data.Entities.ScanLocation scanLocation,
        ScanAccumulator result,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        var locationLabel = FormatScanLocationLabel(scanLocation);
        Report(progress, ScanPhase.ScanningLocation, null, locationLabel, result);

        if (!Directory.Exists(scanLocation.Path))
        {
            result.LocationsSkippedOffline++;
            Report(progress, ScanPhase.LocationUnavailable, null, locationLabel, result);
            return;
        }

        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var filePath in DirectoryEnumerator.EnumerateCandidateFiles(scanLocation.Path))
        {
            cancellationToken.ThrowIfCancellationRequested();
            result.FilesDiscovered++;

            try
            {
                var normalizedPath = Path.GetFullPath(filePath);
                seenPaths.Add(normalizedPath);

                Report(progress, ScanPhase.Hashing, normalizedPath, locationLabel, result);

                if (RomExtensionFilter.IsArchive(normalizedPath))
                {
                    await ProcessArchiveAsync(
                        platformId,
                        scanLocation.Id,
                        normalizedPath,
                        result,
                        cancellationToken);
                }
                else
                {
                    await ProcessLooseFileAsync(
                        platformId,
                        scanLocation.Id,
                        normalizedPath,
                        ContainerType.None,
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

        result.FilesMarkedMissing += _gameFileRepository.MarkMissing(platformId, scanLocation.Id, seenPaths);
        Report(progress, ScanPhase.ScanningLocation, null, locationLabel, result);
    }

    private async Task ProcessLooseFileAsync(
        long platformId,
        long scanLocationId,
        string absolutePath,
        ContainerType containerType,
        ScanAccumulator result,
        CancellationToken cancellationToken)
    {
        var fileInfo = new FileInfo(absolutePath);
        string? sha1 = null;

        try
        {
            sha1 = await FileHasher.ComputeSha1HexAsync(absolutePath, cancellationToken);
        }
        catch
        {
            result.Errors++;
        }

        var upsert = BuildUpsert(platformId, scanLocationId, fileInfo, containerType, sha1);
        ApplyUpsert(upsert, result);
    }

    private async Task ProcessArchiveAsync(
        long platformId,
        long scanLocationId,
        string absolutePath,
        ScanAccumulator result,
        CancellationToken cancellationToken)
    {
        var fileInfo = new FileInfo(absolutePath);
        var containerType = absolutePath.EndsWith(".7z", StringComparison.OrdinalIgnoreCase)
            ? ContainerType.SevenZip
            : ContainerType.Zip;

        string? containerSha1 = null;
        try
        {
            containerSha1 = await FileHasher.ComputeSha1HexAsync(absolutePath, cancellationToken);
        }
        catch
        {
            result.Errors++;
        }

        var upsert = BuildUpsert(platformId, scanLocationId, fileInfo, containerType, containerSha1);
        var outcome = ApplyUpsert(upsert, result);

        IReadOnlyList<ArchiveEntryScanResult> entries;
        try
        {
            entries = await ArchiveScanner.ScanArchiveAsync(absolutePath, cancellationToken);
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
        long platformId,
        long scanLocationId,
        FileInfo fileInfo,
        ContainerType containerType,
        string? sha1)
    {
        var absolutePath = fileInfo.FullName;
        return new GameFileUpsert
        {
            PlatformId = platformId,
            ScanLocationId = scanLocationId,
            AbsolutePath = absolutePath,
            Filename = fileInfo.Name,
            Extension = fileInfo.Extension,
            Size = fileInfo.Length,
            MtimeUtc = fileInfo.LastWriteTimeUtc,
            Sha1 = sha1,
            ContainerType = containerType
        };
    }

    private static string FormatScanLocationLabel(Data.Entities.ScanLocation scanLocation) =>
        string.IsNullOrWhiteSpace(scanLocation.Description)
            ? scanLocation.Path
            : $"{scanLocation.Description} ({scanLocation.Path})";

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

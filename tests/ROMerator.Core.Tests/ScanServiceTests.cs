using System.IO.Compression;
using Microsoft.Data.Sqlite;
using ROMerator.Core.Platforms;
using ROMerator.Core.Options;
using ROMerator.Core.Scanning;
using ROMerator.Core.ScanLocations;
using ROMerator.Data;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

public class ScanServiceTests
{
    [Fact]
    public async Task ScanPlatformAsync_discovers_loose_files_and_archive_entries()
    {
        var databasePath = CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var romPath = Path.Combine(workspace, "sample.nes");
        await File.WriteAllBytesAsync(romPath, [0x4E, 0x45, 0x53, 0x1A]);

        var zipPath = Path.Combine(workspace, "packed.zip");
        await File.WriteAllBytesAsync(zipPath, CreateZipContaining("inner.nes", [0x01, 0x02, 0x03, 0x04]));

        try
        {
            var context = CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            context.ScanLocationService.AddScanLocation(platform.Id, workspace);

            var result = await context.ScanService.ScanPlatformAsync(platform.Id);

            Assert.Equal(2, result.FilesDiscovered);
            Assert.Equal(2, result.FilesAdded);
            Assert.True(result.ArchiveEntriesFound >= 1);

            var looseFile = context.GameFileRepository.GetByAbsolutePath(platform.Id, Path.GetFullPath(romPath));
            Assert.NotNull(looseFile);
            Assert.NotNull(looseFile.Sha1);

            var archiveFile = context.GameFileRepository.GetByAbsolutePath(platform.Id, Path.GetFullPath(zipPath));
            Assert.NotNull(archiveFile);
            Assert.Equal(ContainerType.Zip, archiveFile.ContainerType);
        }
        finally
        {
            CleanupDatabase(databasePath);
            if (Directory.Exists(workspace))
            {
                Directory.Delete(workspace, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_marks_removed_files_missing_on_rescan()
    {
        var databasePath = CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var romPath = Path.Combine(workspace, "keep.nes");
        var removedPath = Path.Combine(workspace, "gone.nes");
        await File.WriteAllBytesAsync(romPath, [0x01]);
        await File.WriteAllBytesAsync(removedPath, [0x02]);

        try
        {
            var context = CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            context.ScanLocationService.AddScanLocation(platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);
            File.Delete(removedPath);

            var result = await context.ScanService.ScanPlatformAsync(platform.Id);

            Assert.Equal(1, result.FilesMarkedMissing);

            var missingFile = context.GameFileRepository.GetByAbsolutePath(
                platform.Id,
                Path.GetFullPath(removedPath));
            Assert.NotNull(missingFile);
            Assert.Equal(FileStatus.Missing, missingFile.Status);

            var activeFile = context.GameFileRepository.GetByAbsolutePath(
                platform.Id,
                Path.GetFullPath(romPath));
            Assert.NotNull(activeFile);
            Assert.Equal(FileStatus.Active, activeFile.Status);
        }
        finally
        {
            CleanupDatabase(databasePath);
            if (Directory.Exists(workspace))
            {
                Directory.Delete(workspace, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_reactivates_file_when_it_reappears()
    {
        var databasePath = CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var romPath = Path.Combine(workspace, "return.nes");
        var content = new byte[] { 0x4E, 0x45, 0x53, 0x1A };
        await File.WriteAllBytesAsync(romPath, content);

        try
        {
            var context = CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            context.ScanLocationService.AddScanLocation(platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);
            File.Delete(romPath);
            await context.ScanService.ScanPlatformAsync(platform.Id);

            var missingFile = context.GameFileRepository.GetByAbsolutePath(
                platform.Id,
                Path.GetFullPath(romPath));
            Assert.NotNull(missingFile);
            Assert.Equal(FileStatus.Missing, missingFile.Status);

            await File.WriteAllBytesAsync(romPath, content);
            await context.ScanService.ScanPlatformAsync(platform.Id);

            var restoredFile = context.GameFileRepository.GetByAbsolutePath(
                platform.Id,
                Path.GetFullPath(romPath));
            Assert.NotNull(restoredFile);
            Assert.Equal(FileStatus.Active, restoredFile.Status);
            Assert.Equal(missingFile.Id, restoredFile.Id);
        }
        finally
        {
            CleanupDatabase(databasePath);
            if (Directory.Exists(workspace))
            {
                Directory.Delete(workspace, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_reports_unchanged_files_on_rescan()
    {
        var databasePath = CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var romPath = Path.Combine(workspace, "stable.nes");
        await File.WriteAllBytesAsync(romPath, [0x01, 0x02, 0x03]);

        try
        {
            var context = CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            context.ScanLocationService.AddScanLocation(platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);
            var result = await context.ScanService.ScanPlatformAsync(platform.Id);

            Assert.Equal(1, result.FilesDiscovered);
            Assert.Equal(0, result.FilesAdded);
            Assert.Equal(0, result.FilesMarkedMissing);

            var files = context.GameFileRepository.GetByPlatformId(platform.Id);
            Assert.Single(files);
            Assert.Equal(FileStatus.Active, files[0].File.Status);
        }
        finally
        {
            CleanupDatabase(databasePath);
            if (Directory.Exists(workspace))
            {
                Directory.Delete(workspace, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_skips_offline_location_without_marking_files_missing()
    {
        var databasePath = CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var romPath = Path.Combine(workspace, "offline.nes");
        await File.WriteAllBytesAsync(romPath, [0x01]);

        try
        {
            var context = CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            context.ScanLocationService.AddScanLocation(platform.Id, workspace, "Test SD card");

            await context.ScanService.ScanPlatformAsync(platform.Id);
            Directory.Delete(workspace, recursive: true);

            var result = await context.ScanService.ScanPlatformAsync(platform.Id);

            Assert.Equal(1, result.LocationsSkippedOffline);
            Assert.Equal(0, result.FilesMarkedMissing);

            var file = context.GameFileRepository.GetByAbsolutePath(
                platform.Id,
                Path.GetFullPath(romPath));
            Assert.NotNull(file);
            Assert.Equal(FileStatus.Active, file.Status);
        }
        finally
        {
            CleanupDatabase(databasePath);
            if (Directory.Exists(workspace))
            {
                Directory.Delete(workspace, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_persists_scan_location_description()
    {
        var databasePath = CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var romPath = Path.Combine(workspace, "labeled.nes");
        await File.WriteAllBytesAsync(romPath, [0x01]);

        try
        {
            var context = CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            context.ScanLocationService.AddScanLocation(platform.Id, workspace, "128GB SD card");

            await context.ScanService.ScanPlatformAsync(platform.Id);

            var locations = context.ScanLocationService.GetScanLocations(platform.Id);
            Assert.Single(locations);
            Assert.Equal("128GB SD card", locations[0].Description);
        }
        finally
        {
            CleanupDatabase(databasePath);
            if (Directory.Exists(workspace))
            {
                Directory.Delete(workspace, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_skips_hash_for_skipped_extensions_by_default()
    {
        var databasePath = CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var chdPath = Path.Combine(workspace, "disc.chd");
        var nesPath = Path.Combine(workspace, "game.nes");
        await File.WriteAllBytesAsync(chdPath, [0x01, 0x02]);
        await File.WriteAllBytesAsync(nesPath, [0x4E, 0x45, 0x53, 0x1A]);

        try
        {
            var context = CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Sega CD", "segacd");
            context.ScanLocationService.AddScanLocation(platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);

            var chdFile = context.GameFileRepository.GetByAbsolutePath(platform.Id, Path.GetFullPath(chdPath));
            var nesFile = context.GameFileRepository.GetByAbsolutePath(platform.Id, Path.GetFullPath(nesPath));
            Assert.NotNull(chdFile);
            Assert.NotNull(nesFile);
            Assert.Null(chdFile.Sha1);
            Assert.NotNull(nesFile.Sha1);
        }
        finally
        {
            CleanupDatabase(databasePath);
            if (Directory.Exists(workspace))
            {
                Directory.Delete(workspace, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_skips_hash_for_files_larger_than_threshold_when_enabled()
    {
        var databasePath = CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var threshold = 1024L;
        var largePath = Path.Combine(workspace, "large.chd");
        await using (var stream = File.Create(largePath))
        {
            stream.SetLength(threshold + 1);
        }

        try
        {
            var context = CreateScanContext(databasePath, options =>
            {
                options.SkipHashForLargeFiles = true;
                options.LargeFileHashThresholdBytes = threshold;
            });
            var platform = context.PlatformService.CreatePlatform("Sega CD", "segacd");
            context.ScanLocationService.AddScanLocation(platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);

            var largeFile = context.GameFileRepository.GetByAbsolutePath(platform.Id, Path.GetFullPath(largePath));
            Assert.NotNull(largeFile);
            Assert.Null(largeFile.Sha1);
            Assert.Equal(threshold + 1, largeFile.Size);
        }
        finally
        {
            CleanupDatabase(databasePath);
            if (Directory.Exists(workspace))
            {
                Directory.Delete(workspace, recursive: true);
            }
        }
    }

    private static ScanTestContext CreateScanContext(
        string databasePath,
        Action<GlobalOptions>? configureOptions = null)
    {
        var connectionFactory = new SqliteConnectionFactory(databasePath);
        var platformRepository = new PlatformRepository(connectionFactory);
        var scanLocationRepository = new ScanLocationRepository(connectionFactory);
        var gameFileRepository = new GameFileRepository(connectionFactory);
        var romSetRepository = new RomSetRepository(connectionFactory);
        var globalOptionsRepository = new GlobalOptionsRepository(connectionFactory);
        var platformService = new PlatformService(platformRepository, new PlatformSeeder(platformRepository));
        var scanLocationService = new ScanLocationService(scanLocationRepository);
        var globalOptionsService = new GlobalOptionsService(globalOptionsRepository);
        if (configureOptions is not null)
        {
            var options = globalOptionsService.GetOptions();
            configureOptions(options);
            globalOptionsService.SaveOptions(options);
        }

        var romSetGroupingService = new RomSetGroupingService(
            scanLocationService,
            gameFileRepository,
            romSetRepository);
        var scanService = new ScanService(
            platformService,
            scanLocationService,
            gameFileRepository,
            romSetGroupingService,
            globalOptionsService);

        return new ScanTestContext(
            scanService,
            platformService,
            scanLocationService,
            gameFileRepository);
    }

    private sealed record ScanTestContext(
        ScanService ScanService,
        PlatformService PlatformService,
        ScanLocationService ScanLocationService,
        GameFileRepository GameFileRepository);

    private static byte[] CreateZipContaining(string entryName, byte[] content)
    {
        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(entryName);
            using var entryStream = entry.Open();
            entryStream.Write(content);
        }

        return memoryStream.ToArray();
    }

    private static string CreateTempDatabasePath()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"romerator-test-{Guid.NewGuid():N}.db");
        DatabaseInitializer.Initialize(databasePath);
        return databasePath;
    }

    private static void CleanupDatabase(string databasePath)
    {
        SqliteConnection.ClearAllPools();

        if (File.Exists(databasePath))
        {
            File.Delete(databasePath);
        }
    }
}

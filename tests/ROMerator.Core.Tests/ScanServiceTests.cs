using System.IO.Compression;
using Microsoft.Data.Sqlite;
using ROMerator.Core.Platforms;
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
            var connectionFactory = new SqliteConnectionFactory(databasePath);
            var platformRepository = new PlatformRepository(connectionFactory);
            var scanLocationRepository = new ScanLocationRepository(connectionFactory);
            var gameFileRepository = new GameFileRepository(connectionFactory);
            var romSetRepository = new RomSetRepository(connectionFactory);
            var platformService = new PlatformService(platformRepository, new PlatformSeeder(platformRepository));
            var scanLocationService = new ScanLocationService(scanLocationRepository);
            var romSetGroupingService = new RomSetGroupingService(
                scanLocationService,
                gameFileRepository,
                romSetRepository);
            var scanService = new ScanService(
                platformService,
                scanLocationService,
                gameFileRepository,
                romSetGroupingService);

            var platform = platformService.CreatePlatform("Nintendo NES", "nes");
            scanLocationService.AddScanLocation(platform.Id, workspace);

            var result = await scanService.ScanPlatformAsync(platform.Id);

            Assert.Equal(2, result.FilesDiscovered);
            Assert.Equal(2, result.FilesAdded);
            Assert.True(result.ArchiveEntriesFound >= 1);

            var looseFile = gameFileRepository.GetByAbsolutePath(platform.Id, Path.GetFullPath(romPath));
            Assert.NotNull(looseFile);
            Assert.NotNull(looseFile.Sha1);

            var archiveFile = gameFileRepository.GetByAbsolutePath(platform.Id, Path.GetFullPath(zipPath));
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

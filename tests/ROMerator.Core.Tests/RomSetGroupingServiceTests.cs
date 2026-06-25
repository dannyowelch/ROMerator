using System.IO.Compression;
using System.Text;
using Microsoft.Data.Sqlite;
using ROMerator.Core.Collection;
using ROMerator.Core.Options;
using ROMerator.Core.Platforms;
using ROMerator.Core.Scanning;
using ROMerator.Core.ScanLocations;
using ROMerator.Data;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

public class RomSetGroupingServiceTests
{
    [Fact]
    public async Task RebuildForPlatformAsync_groups_loose_cue_and_bin_in_subfolder()
    {
        var databasePath = CreateTempDatabasePath();
        var workspace = CreateWorkspace();

        var gameFolder = Path.Combine(workspace, "Panzer Dragoon (USA)");
        Directory.CreateDirectory(gameFolder);

        var cuePath = Path.Combine(gameFolder, "Panzer Dragoon.cue");
        var binPath = Path.Combine(gameFolder, "Panzer Dragoon.bin");
        await File.WriteAllTextAsync(cuePath, """
            FILE "Panzer Dragoon.bin" BINARY
              TRACK 01 MODE2/2352
                INDEX 01 00:00:00
            """);
        await File.WriteAllBytesAsync(binPath, [0x01, 0x02, 0x03, 0x04]);

        try
        {
            var services = CreateServices(databasePath);
            var platform = services.PlatformService.CreatePlatform("Sega Saturn", "saturn");
            services.ScanLocationService.AddScanLocation(platform.Id, workspace);
            await services.ScanService.ScanPlatformAsync(platform.Id);

            var romSets = services.RomSetRepository.GetByPlatformId(platform.Id);
            Assert.Single(romSets);
            Assert.Equal(RomSetType.Folder, romSets[0].SetType);
            Assert.Equal("Panzer Dragoon (USA)", romSets[0].DisplayTitle);
            Assert.Equal(2, romSets[0].Members.Count);

            var collection = services.CollectionService.GetPlatformCollection(platform.Id);
            Assert.Single(collection);
            Assert.Equal("Panzer Dragoon (USA)", collection[0].GameTitle);
            Assert.Equal(RomSetType.Folder, collection[0].RomSetType);
        }
        finally
        {
            Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task RebuildForPlatformAsync_groups_cue_and_iso_inside_zip()
    {
        var databasePath = CreateTempDatabasePath();
        var workspace = CreateWorkspace();

        const string cueContent = """
            FILE "Panzer Dragoon.iso" BINARY
              TRACK 01 MODE2/2352
                INDEX 01 00:00:00
            """;

        var zipPath = Path.Combine(workspace, "Panzer Dragoon (USA).zip");
        await File.WriteAllBytesAsync(
            zipPath,
            CreateZip(
                ("Panzer Dragoon (USA)/Panzer Dragoon.cue", Encoding.UTF8.GetBytes(cueContent)),
                ("Panzer Dragoon (USA)/Panzer Dragoon.iso", [0x01, 0x02, 0x03, 0x04])));

        try
        {
            var services = CreateServices(databasePath);
            var platform = services.PlatformService.CreatePlatform("Sega Saturn", "saturn");
            services.ScanLocationService.AddScanLocation(platform.Id, workspace);
            await services.ScanService.ScanPlatformAsync(platform.Id);

            var romSets = services.RomSetRepository.GetByPlatformId(platform.Id);
            Assert.Single(romSets);
            Assert.Equal(RomSetType.Archive, romSets[0].SetType);
            Assert.Equal("Panzer Dragoon (USA)", romSets[0].DisplayTitle);

            var collection = services.CollectionService.GetPlatformCollection(platform.Id);
            Assert.Single(collection);
            Assert.Equal("Panzer Dragoon (USA)", collection[0].GameTitle);
            Assert.Equal(RomSetType.Archive, collection[0].RomSetType);
        }
        finally
        {
            Cleanup(databasePath, workspace);
        }
    }

    private static TestServices CreateServices(string databasePath)
    {
        var connectionFactory = new SqliteConnectionFactory(databasePath);
        var platformRepository = new PlatformRepository(connectionFactory);
        var scanLocationRepository = new ScanLocationRepository(connectionFactory);
        var gameFileRepository = new GameFileRepository(connectionFactory);
        var romSetRepository = new RomSetRepository(connectionFactory);
        var globalOptionsService = new GlobalOptionsService(new GlobalOptionsRepository(connectionFactory));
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
            romSetGroupingService,
            globalOptionsService);
        var collectionService = new CollectionService(gameFileRepository, romSetRepository);

        return new TestServices(
            platformService,
            scanLocationService,
            scanService,
            romSetRepository,
            collectionService);
    }

    private static byte[] CreateZip(params (string Name, byte[] Content)[] entries)
    {
        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = archive.CreateEntry(name);
                using var entryStream = entry.Open();
                entryStream.Write(content);
            }
        }

        return memoryStream.ToArray();
    }

    private static string CreateWorkspace()
    {
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-romset-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);
        return workspace;
    }

    private static string CreateTempDatabasePath()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"romerator-test-{Guid.NewGuid():N}.db");
        DatabaseInitializer.Initialize(databasePath);
        return databasePath;
    }

    private static void Cleanup(string databasePath, string workspace)
    {
        SqliteConnection.ClearAllPools();

        if (File.Exists(databasePath))
        {
            File.Delete(databasePath);
        }

        if (Directory.Exists(workspace))
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    private sealed record TestServices(
        PlatformService PlatformService,
        ScanLocationService ScanLocationService,
        ScanService ScanService,
        RomSetRepository RomSetRepository,
        CollectionService CollectionService);
}

using Microsoft.Data.Sqlite;
using ROMerator.Core.Options;
using ROMerator.Core.Platforms;
using ROMerator.Core.RomSets;
using ROMerator.Core.Scanning;
using ROMerator.Core.ScanLocations;
using ROMerator.Data;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

public class RomSetManagementServiceTests
{
    [Fact]
    public async Task CreateManualFolderSet_groups_selected_loose_files()
    {
        var databasePath = CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-manual-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var firstPath = Path.Combine(workspace, "game-a.bin");
        var secondPath = Path.Combine(workspace, "game-b.bin");
        await File.WriteAllBytesAsync(firstPath, [0x01]);
        await File.WriteAllBytesAsync(secondPath, [0x02]);

        try
        {
            var services = CreateServices(databasePath);
            var platform = services.PlatformService.CreatePlatform("Sony PlayStation", "psx");
            services.ScanLocationService.AddScanLocation(platform.Id, workspace);
            await services.ScanService.ScanPlatformAsync(platform.Id);

            var files = services.GameFileRepository.GetByPlatformId(platform.Id);
            var fileIds = files.Select(item => item.File.Id).ToList();

            var setId = services.ManagementService.CreateManualFolderSet(platform.Id, fileIds);
            var members = services.RomSetRepository.GetMemberDetails(setId);

            Assert.Equal(2, members.Count);
            Assert.All(members, member => Assert.Equal(RomSetSource.Manual, services.RomSetRepository.GetById(setId)!.Source));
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
        var managementService = new RomSetManagementService(romSetRepository, gameFileRepository);

        return new TestServices(
            platformService,
            scanLocationService,
            scanService,
            gameFileRepository,
            romSetRepository,
            managementService);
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
        GameFileRepository GameFileRepository,
        RomSetRepository RomSetRepository,
        RomSetManagementService ManagementService);
}

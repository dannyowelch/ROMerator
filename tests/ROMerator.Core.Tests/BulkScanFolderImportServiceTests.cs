using ROMerator.Core.Platforms;
using ROMerator.Core.ScanLocations;
using ROMerator.Data;
using ROMerator.Data.Repositories;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

public class BulkScanFolderImportServiceTests
{
    [Fact]
    public void BuildPreview_auto_matches_subfolders_to_platform_slugs()
    {
        var databasePath = CreateTempDatabasePath();
        var rootPath = Path.Combine(Path.GetTempPath(), $"romerator-import-{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(rootPath);
            Directory.CreateDirectory(Path.Combine(rootPath, "nes"));
            Directory.CreateDirectory(Path.Combine(rootPath, "genesis"));
            Directory.CreateDirectory(Path.Combine(rootPath, "unknown-folder"));

            var connectionFactory = new SqliteConnectionFactory(databasePath);
            var platformRepository = new PlatformRepository(connectionFactory);
            var scanLocationRepository = new ScanLocationRepository(connectionFactory);
            var platformService = new PlatformService(platformRepository, new PlatformSeeder(platformRepository));
            var scanLocationService = new ScanLocationService(scanLocationRepository);
            var importService = new BulkScanFolderImportService(platformService, scanLocationService);

            platformService.CreatePlatform("Nintendo NES", "nes");
            platformService.CreatePlatform("Sega Genesis", "genesis");

            var preview = importService.BuildPreview(rootPath);

            Assert.Equal(3, preview.Count);
            Assert.Equal("Nintendo NES", preview.Single(item => item.FolderName == "nes").SuggestedPlatformName);
            Assert.Equal("Sega Genesis", preview.Single(item => item.FolderName == "genesis").SuggestedPlatformName);
            Assert.Null(preview.Single(item => item.FolderName == "unknown-folder").SuggestedPlatformId);
        }
        finally
        {
            if (Directory.Exists(rootPath))
            {
                Directory.Delete(rootPath, recursive: true);
            }

            CleanupDatabase(databasePath);
        }
    }

    [Fact]
    public void Apply_adds_scan_locations_for_selected_mappings()
    {
        var databasePath = CreateTempDatabasePath();
        var rootPath = Path.Combine(Path.GetTempPath(), $"romerator-import-{Guid.NewGuid():N}");
        var nesPath = Path.Combine(rootPath, "nes");

        try
        {
            Directory.CreateDirectory(nesPath);

            var connectionFactory = new SqliteConnectionFactory(databasePath);
            var platformRepository = new PlatformRepository(connectionFactory);
            var scanLocationRepository = new ScanLocationRepository(connectionFactory);
            var platformService = new PlatformService(platformRepository, new PlatformSeeder(platformRepository));
            var scanLocationService = new ScanLocationService(scanLocationRepository);
            var importService = new BulkScanFolderImportService(platformService, scanLocationService);

            var platform = platformService.CreatePlatform("Nintendo NES", "nes");

            var result = importService.Apply(
            [
                new ScanFolderImportRequestItem { FolderPath = nesPath, PlatformId = platform.Id }
            ],
            locationDescription: "128GB SD card");

            Assert.Equal(1, result.AddedCount);
            var location = Assert.Single(scanLocationService.GetScanLocations(platform.Id));
            Assert.Equal("128GB SD card", location.Description);
        }
        finally
        {
            if (Directory.Exists(rootPath))
            {
                Directory.Delete(rootPath, recursive: true);
            }

            CleanupDatabase(databasePath);
        }
    }

    private static string CreateTempDatabasePath()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"romerator-test-{Guid.NewGuid():N}.db");
        DatabaseInitializer.Initialize(databasePath);
        return databasePath;
    }

    private static void CleanupDatabase(string databasePath)
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        if (File.Exists(databasePath))
        {
            File.Delete(databasePath);
        }
    }
}

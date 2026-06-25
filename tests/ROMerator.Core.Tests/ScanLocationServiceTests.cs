using Microsoft.Data.Sqlite;
using ROMerator.Core.Platforms;
using ROMerator.Core.ScanLocations;
using ROMerator.Data;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

public class ScanLocationServiceTests
{
    [Fact]
    public void AddScanLocation_persists_and_prevents_duplicates()
    {
        var databasePath = CreateTempDatabasePath();

        try
        {
            var connectionFactory = new SqliteConnectionFactory(databasePath);
            var platformRepository = new PlatformRepository(connectionFactory);
            var scanLocationRepository = new ScanLocationRepository(connectionFactory);
            var platformService = new PlatformService(platformRepository, new PlatformSeeder(platformRepository));
            var scanLocationService = new ScanLocationService(scanLocationRepository);

            var platform = platformService.CreatePlatform("Nintendo NES", "nes");
            var folderPath = Path.Combine(Path.GetTempPath(), "romerator-scan-test");

            var created = scanLocationService.AddScanLocation(platform.Id, folderPath);
            var locations = scanLocationService.GetScanLocations(platform.Id);

            Assert.Single(locations);
            Assert.Equal(0, created.Priority);
            Assert.True(created.Enabled);
            Assert.Equal(ScanLocationTierHint.Neutral, created.TierHint);

            Assert.Throws<InvalidOperationException>(() =>
                scanLocationService.AddScanLocation(platform.Id, folderPath));
        }
        finally
        {
            CleanupDatabase(databasePath);
        }
    }

    [Fact]
    public void UpdateScanLocation_persists_priority_enabled_and_tier_hint()
    {
        var databasePath = CreateTempDatabasePath();

        try
        {
            var connectionFactory = new SqliteConnectionFactory(databasePath);
            var platformRepository = new PlatformRepository(connectionFactory);
            var scanLocationRepository = new ScanLocationRepository(connectionFactory);
            var platformService = new PlatformService(platformRepository, new PlatformSeeder(platformRepository));
            var scanLocationService = new ScanLocationService(scanLocationRepository);

            var platform = platformService.CreatePlatform("Sega Genesis", "genesis");
            var created = scanLocationService.AddScanLocation(platform.Id, Path.Combine(Path.GetTempPath(), "genesis-roms"));

            var updated = scanLocationService.UpdateScanLocation(
                created.Id,
                priority: 2,
                enabled: false,
                tierHint: ScanLocationTierHint.CuratedSource,
                description: "External USB");

            Assert.Equal(2, updated.Priority);
            Assert.False(updated.Enabled);
            Assert.Equal(ScanLocationTierHint.CuratedSource, updated.TierHint);
            Assert.Equal("External USB", updated.Description);
        }
        finally
        {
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
        SqliteConnection.ClearAllPools();

        if (File.Exists(databasePath))
        {
            File.Delete(databasePath);
        }
    }
}

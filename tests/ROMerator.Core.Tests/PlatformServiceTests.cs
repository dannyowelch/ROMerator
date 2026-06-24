using Microsoft.Data.Sqlite;
using ROMerator.Core.Platforms;
using ROMerator.Data;
using ROMerator.Data.Repositories;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

public class PlatformServiceTests
{
    [Fact]
    public void EnsureDefaultPlatformsSeeded_populates_default_platforms_once()
    {
        var databasePath = CreateTempDatabasePath();

        try
        {
            var connectionFactory = new SqliteConnectionFactory(databasePath);
            var repository = new PlatformRepository(connectionFactory);
            var seeder = new PlatformSeeder(repository);
            var service = new PlatformService(repository, seeder);

            service.EnsureDefaultPlatformsSeeded();
            service.EnsureDefaultPlatformsSeeded();

            var platforms = service.GetAllPlatforms();
            Assert.Equal(DefaultPlatforms.Platforms.Count, platforms.Count);
            Assert.Contains(platforms, platform => platform.Name == "Nintendo NES");
            Assert.Contains(platforms, platform => platform.Slug == "psp");
            Assert.Contains(platforms, platform => platform.Slug == "tg-cd");
            Assert.Contains(platforms, platform => platform.Slug == "cdimono1");
        }
        finally
        {
            CleanupDatabase(databasePath);
        }
    }

    [Fact]
    public void UpdatePlatform_persists_master_paths()
    {
        var databasePath = CreateTempDatabasePath();

        try
        {
            var connectionFactory = new SqliteConnectionFactory(databasePath);
            var repository = new PlatformRepository(connectionFactory);
            var seeder = new PlatformSeeder(repository);
            var service = new PlatformService(repository, seeder);

            var created = service.CreatePlatform("Test Platform");
            var updated = service.UpdatePlatform(
                created.Id,
                created.Name,
                created.Slug,
                @"D:\Roms\Curated\Test",
                @"D:\Roms\Archive\Test");

            Assert.Equal(@"D:\Roms\Curated\Test", updated.CuratedMasterPath);
            Assert.Equal(@"D:\Roms\Archive\Test", updated.ArchiveMasterPath);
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

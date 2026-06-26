using Microsoft.Data.Sqlite;
using ROMerator.Core.Collection;
using ROMerator.Core.Options;
using ROMerator.Core.Platforms;
using ROMerator.Core.RomCollections;
using ROMerator.Core.RomSets;
using ROMerator.Core.Scanning;
using ROMerator.Data;
using ROMerator.Data.Repositories;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

internal static class TestCollectionHelper
{
    public static string CreateTempDatabasePath()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"romerator-test-{Guid.NewGuid():N}.db");
        DatabaseInitializer.Initialize(databasePath);
        return databasePath;
    }

    public static void CleanupDatabase(string databasePath)
    {
        SqliteConnection.ClearAllPools();

        if (File.Exists(databasePath))
        {
            File.Delete(databasePath);
        }
    }

    public static void Cleanup(string databasePath, string workspace)
    {
        CleanupDatabase(databasePath);

        if (Directory.Exists(workspace))
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    public static ScanTestContext CreateScanContext(
        string databasePath,
        Action<GlobalOptions>? configureOptions = null)
    {
        var connectionFactory = new SqliteConnectionFactory(databasePath);
        var platformRepository = new PlatformRepository(connectionFactory);
        var romCollectionRepository = new RomCollectionRepository(connectionFactory);
        var collectionPlatformFolderRepository = new CollectionPlatformFolderRepository(connectionFactory);
        var collectionUnmappedFolderRepository = new CollectionUnmappedFolderRepository(connectionFactory);
        var gameFileRepository = new GameFileRepository(connectionFactory);
        var romSetRepository = new RomSetRepository(connectionFactory);
        var globalOptionsRepository = new GlobalOptionsRepository(connectionFactory);
        var platformService = new PlatformService(platformRepository, new PlatformSeeder(platformRepository));
        var collectionService = new RomCollectionService(
            romCollectionRepository,
            collectionPlatformFolderRepository,
            collectionUnmappedFolderRepository,
            gameFileRepository,
            romSetRepository);
        var globalOptionsService = new GlobalOptionsService(globalOptionsRepository);

        if (configureOptions is not null)
        {
            var options = globalOptionsService.GetOptions();
            configureOptions(options);
            globalOptionsService.SaveOptions(options);
        }

        var romSetGroupingService = new RomSetGroupingService(
            collectionService,
            gameFileRepository,
            romSetRepository);
        var scanService = new ScanService(
            platformService,
            collectionService,
            gameFileRepository,
            romSetGroupingService,
            globalOptionsService);
        var libraryService = new PlatformLibraryService(gameFileRepository, romSetRepository);
        var managementService = new RomSetManagementService(romSetRepository, gameFileRepository);

        return new ScanTestContext(
            scanService,
            platformService,
            collectionService,
            gameFileRepository,
            romSetRepository,
            libraryService,
            managementService);
    }

    public static void RegisterCollectionRoot(
        RomCollectionService collectionService,
        long platformId,
        string collectionRootPath)
    {
        var collection = collectionService.CreateCollection("Test Collection", collectionRootPath);
        collectionService.AddPlatformFolder(collection.Id, platformId, ".");
    }
}

internal sealed record ScanTestContext(
    ScanService ScanService,
    PlatformService PlatformService,
    RomCollectionService CollectionService,
    GameFileRepository GameFileRepository,
    RomSetRepository RomSetRepository,
    PlatformLibraryService LibraryService,
    RomSetManagementService ManagementService);

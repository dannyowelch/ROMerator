using ROMerator.Core.Platforms;
using ROMerator.Core.RomCollections;
using ROMerator.Core.ScanLocations;
using ROMerator.Data;
using ROMerator.Data.Repositories;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

public class RomCollectionImportServiceTests
{
    [Fact]
    public void BuildPreview_auto_matches_subfolders_to_platform_slugs()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var rootPath = Path.Combine(Path.GetTempPath(), $"romerator-import-{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(rootPath);
            Directory.CreateDirectory(Path.Combine(rootPath, "nes"));
            Directory.CreateDirectory(Path.Combine(rootPath, "genesis"));
            Directory.CreateDirectory(Path.Combine(rootPath, "unknown-folder"));

            var connectionFactory = new SqliteConnectionFactory(databasePath);
            var platformRepository = new PlatformRepository(connectionFactory);
            var romCollectionRepository = new RomCollectionRepository(connectionFactory);
            var collectionPlatformFolderRepository = new CollectionPlatformFolderRepository(connectionFactory);
            var collectionUnmappedFolderRepository = new CollectionUnmappedFolderRepository(connectionFactory);
            var platformService = new PlatformService(platformRepository, new PlatformSeeder(platformRepository));
            var collectionService = new RomCollectionService(
                romCollectionRepository,
                collectionPlatformFolderRepository,
                collectionUnmappedFolderRepository,
                new GameFileRepository(connectionFactory),
                new RomSetRepository(connectionFactory));
            var importService = new RomCollectionImportService(platformService, collectionService);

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

            TestCollectionHelper.CleanupDatabase(databasePath);
        }
    }

    [Fact]
    public void Apply_creates_collection_with_platform_folders()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var rootPath = Path.Combine(Path.GetTempPath(), $"romerator-import-{Guid.NewGuid():N}");
        var nesPath = Path.Combine(rootPath, "nes");

        try
        {
            Directory.CreateDirectory(nesPath);

            var connectionFactory = new SqliteConnectionFactory(databasePath);
            var platformRepository = new PlatformRepository(connectionFactory);
            var romCollectionRepository = new RomCollectionRepository(connectionFactory);
            var collectionPlatformFolderRepository = new CollectionPlatformFolderRepository(connectionFactory);
            var collectionUnmappedFolderRepository = new CollectionUnmappedFolderRepository(connectionFactory);
            var platformService = new PlatformService(platformRepository, new PlatformSeeder(platformRepository));
            var collectionService = new RomCollectionService(
                romCollectionRepository,
                collectionPlatformFolderRepository,
                collectionUnmappedFolderRepository,
                new GameFileRepository(connectionFactory),
                new RomSetRepository(connectionFactory));
            var importService = new RomCollectionImportService(platformService, collectionService);

            var platform = platformService.CreatePlatform("Nintendo NES", "nes");

            var result = importService.Apply(
                "SD Card",
                rootPath,
            [
                new ScanFolderImportRequestItem { FolderPath = nesPath, PlatformId = platform.Id }
            ],
            description: "128GB SD card");

            Assert.Equal(1, result.AddedCount);
            var collection = collectionService.GetCollection(result.CollectionId);
            Assert.NotNull(collection);
            Assert.Equal("SD Card", collection.Name);
            Assert.Equal("128GB SD card", collection.Description);
            var folder = Assert.Single(collectionService.GetPlatformFolders(result.CollectionId));
            Assert.Equal("nes", folder.RelativeFolderPath);
        }
        finally
        {
            if (Directory.Exists(rootPath))
            {
                Directory.Delete(rootPath, recursive: true);
            }

            TestCollectionHelper.CleanupDatabase(databasePath);
        }
    }

    [Fact]
    public void BuildUnmappedFolderPreview_excludes_already_mapped_folders()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var rootPath = Path.Combine(Path.GetTempPath(), $"romerator-import-{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(rootPath);
            Directory.CreateDirectory(Path.Combine(rootPath, "nes"));
            Directory.CreateDirectory(Path.Combine(rootPath, "genesis"));
            Directory.CreateDirectory(Path.Combine(rootPath, "unknown-folder"));

            var connectionFactory = new SqliteConnectionFactory(databasePath);
            var platformRepository = new PlatformRepository(connectionFactory);
            var romCollectionRepository = new RomCollectionRepository(connectionFactory);
            var collectionPlatformFolderRepository = new CollectionPlatformFolderRepository(connectionFactory);
            var collectionUnmappedFolderRepository = new CollectionUnmappedFolderRepository(connectionFactory);
            var platformService = new PlatformService(platformRepository, new PlatformSeeder(platformRepository));
            var collectionService = new RomCollectionService(
                romCollectionRepository,
                collectionPlatformFolderRepository,
                collectionUnmappedFolderRepository,
                new GameFileRepository(connectionFactory),
                new RomSetRepository(connectionFactory));
            var importService = new RomCollectionImportService(platformService, collectionService);

            var preview = importService.BuildUnmappedFolderPreview(rootPath, ["nes"]);

            Assert.Equal(2, preview.Count);
            Assert.Contains(preview, item => item.FolderName == "genesis");
            Assert.Contains(preview, item => item.FolderName == "unknown-folder");
            Assert.DoesNotContain(preview, item => item.FolderName == "nes");
        }
        finally
        {
            if (Directory.Exists(rootPath))
            {
                Directory.Delete(rootPath, recursive: true);
            }

            TestCollectionHelper.CleanupDatabase(databasePath);
        }
    }

    [Fact]
    public void AddPlatformFolder_allows_multiple_folders_for_same_platform()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var rootPath = Path.Combine(Path.GetTempPath(), $"romerator-import-{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(rootPath);
            Directory.CreateDirectory(Path.Combine(rootPath, "nes"));
            Directory.CreateDirectory(Path.Combine(rootPath, "nes-hacks"));

            var connectionFactory = new SqliteConnectionFactory(databasePath);
            var platformRepository = new PlatformRepository(connectionFactory);
            var romCollectionRepository = new RomCollectionRepository(connectionFactory);
            var collectionPlatformFolderRepository = new CollectionPlatformFolderRepository(connectionFactory);
            var collectionUnmappedFolderRepository = new CollectionUnmappedFolderRepository(connectionFactory);
            var platformService = new PlatformService(platformRepository, new PlatformSeeder(platformRepository));
            var collectionService = new RomCollectionService(
                romCollectionRepository,
                collectionPlatformFolderRepository,
                collectionUnmappedFolderRepository,
                new GameFileRepository(connectionFactory),
                new RomSetRepository(connectionFactory));

            var platform = platformService.CreatePlatform("Nintendo NES", "nes");
            var collection = collectionService.CreateCollection("Test", rootPath);

            collectionService.AddPlatformFolder(collection.Id, platform.Id, "nes");
            var secondFolder = collectionService.AddPlatformFolder(collection.Id, platform.Id, "nes-hacks");

            var folders = collectionService.GetPlatformFolders(collection.Id);
            Assert.Equal(2, folders.Count);
            Assert.All(folders, folder => Assert.Equal(platform.Id, folder.PlatformId));
            Assert.Equal("nes-hacks", secondFolder.RelativeFolderPath);
        }
        finally
        {
            if (Directory.Exists(rootPath))
            {
                Directory.Delete(rootPath, recursive: true);
            }

            TestCollectionHelper.CleanupDatabase(databasePath);
        }
    }
}

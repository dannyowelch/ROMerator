using ROMerator.Core.Platforms;
using ROMerator.Core.RomCollections;
using ROMerator.Data;
using ROMerator.Data.Repositories;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

public class CollectionFolderSyncServiceTests
{
    [Fact]
    public void BuildPreview_excludes_stored_unmapped_folders()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var rootPath = Path.Combine(Path.GetTempPath(), $"romerator-sync-{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(rootPath);
            Directory.CreateDirectory(Path.Combine(rootPath, "nes"));
            Directory.CreateDirectory(Path.Combine(rootPath, "cave"));
            Directory.CreateDirectory(Path.Combine(rootPath, "brand-new"));

            var context = CreateContext(databasePath, rootPath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            var collection = context.CollectionService.CreateCollection("Test", rootPath);
            context.CollectionService.AddPlatformFolder(collection.Id, platform.Id, "nes");
            context.CollectionService.AddUnmappedFolder(collection.Id, "cave");

            var preview = context.SyncService.BuildPreview(collection.Id, rootPath);

            Assert.Equal(1, preview.UnchangedCount);
            Assert.Empty(preview.MissingMappings);
            Assert.Equal("brand-new", Assert.Single(preview.NewFolders).FolderName);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, rootPath);
        }
    }

    [Fact]
    public void BuildPreview_reports_new_and_missing_folders_without_mutating_database()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var rootPath = Path.Combine(Path.GetTempPath(), $"romerator-sync-{Guid.NewGuid():N}");
        var nesPath = Path.Combine(rootPath, "nes");
        var genesisPath = Path.Combine(rootPath, "genesis");

        try
        {
            Directory.CreateDirectory(nesPath);
            Directory.CreateDirectory(genesisPath);

            var context = CreateContext(databasePath, rootPath);
            var nesPlatform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            var genesisPlatform = context.PlatformService.CreatePlatform("Sega Genesis", "genesis");
            var collection = context.CollectionService.CreateCollection("Test", rootPath);
            context.CollectionService.AddPlatformFolder(collection.Id, nesPlatform.Id, "nes");
            context.CollectionService.AddPlatformFolder(collection.Id, genesisPlatform.Id, "removed-folder");

            Directory.CreateDirectory(Path.Combine(rootPath, "brand-new"));

            var preview = context.SyncService.BuildPreview(collection.Id, rootPath);

            Assert.Equal(1, preview.UnchangedCount);
            Assert.Equal("removed-folder", Assert.Single(preview.MissingMappings).RelativeFolderPath);
            Assert.Contains(preview.NewFolders, item => item.FolderName == "brand-new");
            Assert.Contains(preview.NewFolders, item => item.FolderName == "genesis");
            Assert.Equal(2, context.CollectionService.GetPlatformFolders(collection.Id).Count);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, rootPath);
        }
    }

    [Fact]
    public void Commit_removes_unpaired_missing_mappings_and_persists_new_unmapped_folders()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var rootPath = Path.Combine(Path.GetTempPath(), $"romerator-sync-{Guid.NewGuid():N}");
        var nesPath = Path.Combine(rootPath, "nes");

        try
        {
            Directory.CreateDirectory(nesPath);
            Directory.CreateDirectory(Path.Combine(rootPath, "genesis"));

            var context = CreateContext(databasePath, rootPath);
            var nesPlatform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            var genesisPlatform = context.PlatformService.CreatePlatform("Sega Genesis", "genesis");
            var collection = context.CollectionService.CreateCollection("Test", rootPath);
            context.CollectionService.AddPlatformFolder(collection.Id, nesPlatform.Id, "nes");
            context.CollectionService.AddPlatformFolder(collection.Id, genesisPlatform.Id, "old-folder");

            var preview = context.SyncService.BuildPreview(collection.Id, rootPath);
            var result = context.SyncService.Commit(collection.Id, rootPath, preview, []);

            Assert.Equal(1, result.UnchangedCount);
            Assert.Equal(0, result.RenamedCount);
            Assert.Equal(1, result.RemovedCount);
            Assert.Equal(1, result.AddedUnmappedCount);
            Assert.Equal("old-folder", Assert.Single(result.RemovedFolderPaths));
            Assert.Equal("genesis", Assert.Single(result.AddedFolderPaths));
            Assert.Single(context.CollectionService.GetPlatformFolders(collection.Id));
            Assert.Equal("genesis", Assert.Single(context.CollectionService.GetUnmappedFolders(collection.Id)).RelativeFolderPath);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, rootPath);
        }
    }

    [Fact]
    public void Commit_applies_user_pairings_as_renames()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var rootPath = Path.Combine(Path.GetTempPath(), $"romerator-sync-{Guid.NewGuid():N}");
        var oldFolderPath = Path.Combine(rootPath, "nes");
        var newFolderPath = Path.Combine(rootPath, "Nintendo - NES");

        try
        {
            Directory.CreateDirectory(oldFolderPath);
            File.WriteAllText(Path.Combine(oldFolderPath, "game.nes"), "rom");

            var context = CreateContext(databasePath, rootPath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            var collection = context.CollectionService.CreateCollection("Test", rootPath);
            var mapping = context.CollectionService.AddPlatformFolder(collection.Id, platform.Id, "nes");
            context.GameFileRepository.Upsert(new GameFileUpsert
            {
                CollectionId = collection.Id,
                PlatformId = platform.Id,
                CollectionPlatformFolderId = mapping.Id,
                RelativePath = "nes/game.nes",
                Filename = "game.nes",
                Extension = ".nes",
                Size = 3,
                MtimeUtc = DateTime.UtcNow
            });

            Directory.Move(oldFolderPath, newFolderPath);

            var preview = context.SyncService.BuildPreview(collection.Id, rootPath);
            var missing = Assert.Single(preview.MissingMappings);
            var result = context.SyncService.Commit(
                collection.Id,
                rootPath,
                preview,
                [new CollectionFolderSyncPairing(missing.MappingId, "Nintendo - NES")]);

            Assert.Equal(1, result.RenamedCount);
            Assert.Equal(0, result.RemovedCount);
            Assert.Equal(0, result.AddedUnmappedCount);

            var updatedMapping = Assert.Single(context.CollectionService.GetPlatformFolders(collection.Id));
            Assert.Equal("Nintendo - NES", updatedMapping.RelativeFolderPath);
            Assert.NotNull(context.GameFileRepository.GetByRelativePath(collection.Id, "Nintendo - NES/game.nes"));
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, rootPath);
        }
    }

    [Fact]
    public void AddPlatformFolder_removes_matching_unmapped_entry()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var rootPath = Path.Combine(Path.GetTempPath(), $"romerator-sync-{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(Path.Combine(rootPath, "cave"));

            var context = CreateContext(databasePath, rootPath);
            var platform = context.PlatformService.CreatePlatform("Cave", "cave");
            var collection = context.CollectionService.CreateCollection("Test", rootPath);
            context.CollectionService.AddUnmappedFolder(collection.Id, "cave");

            context.CollectionService.AddPlatformFolder(collection.Id, platform.Id, "cave");

            Assert.Empty(context.CollectionService.GetUnmappedFolders(collection.Id));
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, rootPath);
        }
    }

    private static SyncTestContext CreateContext(string databasePath, string rootPath)
    {
        var connectionFactory = new SqliteConnectionFactory(databasePath);
        var platformRepository = new PlatformRepository(connectionFactory);
        var romCollectionRepository = new RomCollectionRepository(connectionFactory);
        var collectionPlatformFolderRepository = new CollectionPlatformFolderRepository(connectionFactory);
        var collectionUnmappedFolderRepository = new CollectionUnmappedFolderRepository(connectionFactory);
        var gameFileRepository = new GameFileRepository(connectionFactory);
        var romSetRepository = new RomSetRepository(connectionFactory);
        var platformService = new PlatformService(platformRepository, new PlatformSeeder(platformRepository));
        var collectionService = new RomCollectionService(
            romCollectionRepository,
            collectionPlatformFolderRepository,
            collectionUnmappedFolderRepository,
            gameFileRepository,
            romSetRepository);
        var syncService = new CollectionFolderSyncService(collectionService, platformService);

        return new SyncTestContext(
            syncService,
            platformService,
            collectionService,
            gameFileRepository,
            rootPath);
    }

    private sealed record SyncTestContext(
        CollectionFolderSyncService SyncService,
        PlatformService PlatformService,
        RomCollectionService CollectionService,
        GameFileRepository GameFileRepository,
        string RootPath);
}

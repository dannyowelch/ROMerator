using Microsoft.Data.Sqlite;
using ROMerator.Core.Platforms;
using ROMerator.Core.RomCollections;
using ROMerator.Data;
using ROMerator.Data.Entities;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

public class RomCollectionServiceTests
{
    [Fact]
    public void ReassignPlatformFolder_updates_mapping_files_and_rom_sets()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();

        try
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

            var oldPlatform = platformService.CreatePlatform("Old SNES", "snes-old");
            var newPlatform = platformService.CreatePlatform("Nintendo SNES", "snes");
            var collection = collectionService.CreateCollection("Launchbox", @"D:\LaunchBox\Games");
            var mapping = collectionService.AddPlatformFolder(
                collection.Id,
                oldPlatform.Id,
                "Super Nintendo (SNES)");

            var fileId = gameFileRepository.Upsert(new GameFileUpsert
            {
                CollectionId = collection.Id,
                PlatformId = oldPlatform.Id,
                CollectionPlatformFolderId = mapping.Id,
                RelativePath = "Super Nintendo (SNES)/game.sfc",
                Filename = "game.sfc",
                Extension = "sfc",
                Size = 1024,
                MtimeUtc = DateTime.UtcNow,
                Sha1 = "abc123"
            }).FileId;

            var romSetId = romSetRepository.CreateSet(collection.Id, oldPlatform.Id, new RomSetUpsert
            {
                SetType = RomSetType.Single,
                PrimaryFileId = fileId,
                DisplayTitle = "Test Game",
                FolderPath = "Super Nintendo (SNES)",
                Source = RomSetSource.Auto,
                Members =
                [
                    new RomSetMemberUpsert { FileId = fileId, Role = "primary" }
                ]
            });

            var reassigned = collectionService.ReassignPlatformFolder(mapping.Id, newPlatform.Id);

            Assert.Equal(newPlatform.Id, reassigned.PlatformId);

            var reloadedMapping = collectionPlatformFolderRepository.GetById(mapping.Id)!;
            Assert.Equal(newPlatform.Id, reloadedMapping.PlatformId);

            var file = gameFileRepository.GetByRelativePath(collection.Id, "Super Nintendo (SNES)/game.sfc")!;
            Assert.Equal(newPlatform.Id, file.PlatformId);

            var romSet = romSetRepository.GetById(romSetId)!;
            Assert.Equal(newPlatform.Id, romSet.PlatformId);
        }
        finally
        {
            TestCollectionHelper.CleanupDatabase(databasePath);
        }
    }

    [Fact]
    public void ReassignPlatformFolder_is_noop_when_platform_unchanged()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();

        try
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

            var platform = platformService.CreatePlatform("Nintendo SNES", "snes");
            var collection = collectionService.CreateCollection("Launchbox", @"D:\LaunchBox\Games");
            var mapping = collectionService.AddPlatformFolder(collection.Id, platform.Id, "Super Nintendo (SNES)");

            var reassigned = collectionService.ReassignPlatformFolder(mapping.Id, platform.Id);

            Assert.Equal(platform.Id, reassigned.PlatformId);
            Assert.Equal(platform.Id, collectionPlatformFolderRepository.GetById(mapping.Id)!.PlatformId);
        }
        finally
        {
            TestCollectionHelper.CleanupDatabase(databasePath);
        }
    }
}

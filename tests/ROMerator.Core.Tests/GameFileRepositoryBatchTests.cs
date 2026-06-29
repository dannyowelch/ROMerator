using ROMerator.Data;
using ROMerator.Data.Entities;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Tests;

public sealed class GameFileRepositoryBatchTests
{
    [Fact]
    public void GetPrimaryArchiveEntrySha1ByContainerFileIds_batches_large_in_clauses()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();

        try
        {
            var connectionFactory = new SqliteConnectionFactory(databasePath);
            var collectionRepository = new RomCollectionRepository(connectionFactory);
            var platformRepository = new PlatformRepository(connectionFactory);
            var folderRepository = new CollectionPlatformFolderRepository(connectionFactory);
            var gameFileRepository = new GameFileRepository(connectionFactory);

            var collectionId = collectionRepository.Insert(new RomCollection
            {
                Name = "Batch Test",
                RootPath = "C:\\roms",
                Enabled = true
            });
            var platformId = platformRepository.Insert(new Platform
            {
                Name = "Test Platform",
                Slug = "test-platform"
            });
            var folderId = folderRepository.Insert(new CollectionPlatformFolder
            {
                CollectionId = collectionId,
                PlatformId = platformId,
                RelativeFolderPath = "games",
                Enabled = true
            });

            var containerFileIds = new List<long>();
            for (var index = 0; index < 600; index++)
            {
                var upsert = new GameFileUpsert
                {
                    CollectionId = collectionId,
                    PlatformId = platformId,
                    CollectionPlatformFolderId = folderId,
                    RelativePath = $"games/archive{index}.zip",
                    Filename = $"archive{index}.zip",
                    Extension = ".zip",
                    Size = 1024,
                    MtimeUtc = DateTime.UtcNow,
                    Sha1 = null,
                    ContainerType = ContainerType.Zip
                };
                var outcome = gameFileRepository.Upsert(upsert);
                containerFileIds.Add(outcome.FileId);
                gameFileRepository.ReplaceArchiveEntries(outcome.FileId, [
                    new ArchiveEntryUpsert
                    {
                        InnerPath = "game.bin",
                        Size = 512,
                        Sha1 = $"sha1-{index:D4}"
                    }
                ]);
            }

            var results = gameFileRepository.GetPrimaryArchiveEntrySha1ByContainerFileIds(containerFileIds);

            Assert.Equal(containerFileIds.Count, results.Count);
            Assert.Equal("sha1-0599", results[containerFileIds[599]]);
        }
        finally
        {
            TestCollectionHelper.CleanupDatabase(databasePath);
        }
    }
}

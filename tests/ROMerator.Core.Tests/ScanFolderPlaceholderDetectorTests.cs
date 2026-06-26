using Microsoft.Data.Sqlite;
using ROMerator.Core.Platforms;
using ROMerator.Core.RomCollections;
using ROMerator.Core.ScanLocations;
using ROMerator.Data;
using ROMerator.Data.Repositories;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Tests;

public class ScanFolderPlaceholderDetectorTests
{
    [Fact]
    public void IsPlaceholderFolder_returns_true_for_empty_folder()
    {
        var folderPath = CreateTempFolder();

        try
        {
            Assert.True(ScanFolderPlaceholderDetector.IsPlaceholderFolder(folderPath));
            Assert.Equal("Empty folder", ScanFolderPlaceholderDetector.DescribePlaceholder(folderPath));
        }
        finally
        {
            Directory.Delete(folderPath, recursive: true);
        }
    }

    [Fact]
    public void IsPlaceholderFolder_returns_true_for_esde_systeminfo_only_folder()
    {
        var folderPath = CreateTempFolder();

        try
        {
            File.WriteAllText(Path.Combine(folderPath, "systeminfo.txt"), "placeholder");

            Assert.True(ScanFolderPlaceholderDetector.IsPlaceholderFolder(folderPath));
            Assert.Equal(
                "ES-DE placeholder (systeminfo.txt only)",
                ScanFolderPlaceholderDetector.DescribePlaceholder(folderPath));
        }
        finally
        {
            Directory.Delete(folderPath, recursive: true);
        }
    }

    [Fact]
    public void IsPlaceholderFolder_returns_false_when_rom_files_are_present()
    {
        var folderPath = CreateTempFolder();

        try
        {
            File.WriteAllText(Path.Combine(folderPath, "systeminfo.txt"), "placeholder");
            File.WriteAllText(Path.Combine(folderPath, "game.nes"), "rom");

            Assert.False(ScanFolderPlaceholderDetector.IsPlaceholderFolder(folderPath));
            Assert.Null(ScanFolderPlaceholderDetector.DescribePlaceholder(folderPath));
        }
        finally
        {
            Directory.Delete(folderPath, recursive: true);
        }
    }

    [Fact]
    public void BuildPreview_does_not_suggest_import_for_placeholder_folders()
    {
        var databasePath = CreateTempDatabasePath();
        var rootPath = Path.Combine(Path.GetTempPath(), $"romerator-import-{Guid.NewGuid():N}");
        var nesPath = Path.Combine(rootPath, "nes");
        var genesisPath = Path.Combine(rootPath, "genesis");

        try
        {
            Directory.CreateDirectory(nesPath);
            Directory.CreateDirectory(genesisPath);
            File.WriteAllText(Path.Combine(nesPath, "systeminfo.txt"), "placeholder");
            File.WriteAllText(Path.Combine(genesisPath, "sonic.bin"), "rom");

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

            Assert.False(preview.Single(item => item.FolderName == "nes").SuggestImport);
            Assert.True(preview.Single(item => item.FolderName == "genesis").SuggestImport);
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

    private static string CreateTempFolder()
    {
        var folderPath = Path.Combine(Path.GetTempPath(), $"romerator-placeholder-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folderPath);
        return folderPath;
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

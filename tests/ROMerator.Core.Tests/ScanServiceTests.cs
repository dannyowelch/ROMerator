using System.IO.Compression;
using Microsoft.Data.Sqlite;
using ROMerator.Core.Options;
using ROMerator.Core.RomCollections;
using ROMerator.Core.Scanning;
using ROMerator.Data;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Tests;

public class ScanServiceTests
{
    [Fact]
    public async Task ScanPlatformAsync_discovers_loose_files_and_archive_entries()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var romPath = Path.Combine(workspace, "sample.nes");
        await File.WriteAllBytesAsync(romPath, [0x4E, 0x45, 0x53, 0x1A]);

        var zipPath = Path.Combine(workspace, "packed.zip");
        await File.WriteAllBytesAsync(zipPath, CreateZipContaining("inner.nes", [0x01, 0x02, 0x03, 0x04]));

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            var result = await context.ScanService.ScanPlatformAsync(platform.Id);

            Assert.Equal(2, result.FilesDiscovered);
            Assert.Equal(2, result.FilesAdded);
            Assert.True(result.ArchiveEntriesFound >= 1);

            var collection = Assert.Single(context.CollectionService.GetAllCollections());
            var relativeRom = CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(romPath));
            var looseFile = context.GameFileRepository.GetByRelativePath(collection.Id, relativeRom);
            Assert.NotNull(looseFile);
            Assert.NotNull(looseFile.Sha1);

            var relativeZip = CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(zipPath));
            var archiveFile = context.GameFileRepository.GetByRelativePath(collection.Id, relativeZip);
            Assert.NotNull(archiveFile);
            Assert.Equal(ContainerType.Zip, archiveFile.ContainerType);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_marks_removed_files_missing_on_rescan()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var romPath = Path.Combine(workspace, "keep.nes");
        var removedPath = Path.Combine(workspace, "gone.nes");
        await File.WriteAllBytesAsync(romPath, [0x01]);
        await File.WriteAllBytesAsync(removedPath, [0x02]);

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);
            File.Delete(removedPath);

            var result = await context.ScanService.ScanPlatformAsync(platform.Id);

            Assert.Equal(1, result.FilesMarkedMissing);

            var collection = Assert.Single(context.CollectionService.GetAllCollections());
            var relativeRemoved = CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(removedPath));
            var missingFile = context.GameFileRepository.GetByRelativePath(collection.Id, relativeRemoved);
            Assert.NotNull(missingFile);
            Assert.Equal(FileStatus.Missing, missingFile.Status);

            var relativeKeep = CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(romPath));
            var activeFile = context.GameFileRepository.GetByRelativePath(collection.Id, relativeKeep);
            Assert.NotNull(activeFile);
            Assert.Equal(FileStatus.Active, activeFile.Status);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_reactivates_file_when_it_reappears()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var romPath = Path.Combine(workspace, "return.nes");
        var content = new byte[] { 0x4E, 0x45, 0x53, 0x1A };
        await File.WriteAllBytesAsync(romPath, content);

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);
            File.Delete(romPath);
            await context.ScanService.ScanPlatformAsync(platform.Id);

            var collection = Assert.Single(context.CollectionService.GetAllCollections());
            var relativePath = CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(romPath));
            var missingFile = context.GameFileRepository.GetByRelativePath(collection.Id, relativePath);
            Assert.NotNull(missingFile);
            Assert.Equal(FileStatus.Missing, missingFile.Status);

            await File.WriteAllBytesAsync(romPath, content);
            await context.ScanService.ScanPlatformAsync(platform.Id);

            var restoredFile = context.GameFileRepository.GetByRelativePath(collection.Id, relativePath);
            Assert.NotNull(restoredFile);
            Assert.Equal(FileStatus.Active, restoredFile.Status);
            Assert.Equal(missingFile.Id, restoredFile.Id);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_reports_unchanged_files_on_rescan()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var romPath = Path.Combine(workspace, "stable.nes");
        await File.WriteAllBytesAsync(romPath, [0x01, 0x02, 0x03]);

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);
            var result = await context.ScanService.ScanPlatformAsync(platform.Id);

            Assert.Equal(1, result.FilesDiscovered);
            Assert.Equal(1, result.FilesUnchanged);
            Assert.Equal(0, result.FilesAdded);
            Assert.Equal(0, result.FilesUpdated);
            Assert.Equal(0, result.FilesMarkedMissing);

            var files = context.GameFileRepository.GetByPlatformId(platform.Id);
            Assert.Single(files);
            Assert.Equal(FileStatus.Active, files[0].File.Status);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_skips_offline_location_without_marking_files_missing()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var romPath = Path.Combine(workspace, "offline.nes");
        await File.WriteAllBytesAsync(romPath, [0x01]);

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);
            Directory.Delete(workspace, recursive: true);

            var result = await context.ScanService.ScanPlatformAsync(platform.Id);

            Assert.Equal(1, result.LocationsSkippedOffline);
            Assert.Equal(0, result.FilesMarkedMissing);

            var collection = Assert.Single(context.CollectionService.GetAllCollections());
            var relativePath = CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(romPath));
            var file = context.GameFileRepository.GetByRelativePath(collection.Id, relativePath);
            Assert.NotNull(file);
            Assert.Equal(FileStatus.Active, file.Status);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanCollectionAsync_persists_collection_metadata()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var romPath = Path.Combine(workspace, "labeled.nes");
        await File.WriteAllBytesAsync(romPath, [0x01]);

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            var collection = context.CollectionService.CreateCollection("128GB SD card", workspace, "Portable card");
            context.CollectionService.AddPlatformFolder(collection.Id, platform.Id, ".");

            await context.ScanService.ScanCollectionAsync(collection.Id);

            var updated = context.CollectionService.GetCollection(collection.Id);
            Assert.NotNull(updated);
            Assert.NotNull(updated.LastScannedAt);
            Assert.Equal("Portable card", updated.Description);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_skips_hash_for_skipped_extensions_by_default()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var chdPath = Path.Combine(workspace, "disc.chd");
        var cuePath = Path.Combine(workspace, "game.cue");
        await File.WriteAllBytesAsync(chdPath, [0x01, 0x02]);
        await File.WriteAllTextAsync(cuePath, "FILE \"disc.bin\" BINARY\n  TRACK 01 MODE1/2352\n    INDEX 01 00:00:00\n");

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Sega CD", "segacd");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);

            var collection = Assert.Single(context.CollectionService.GetAllCollections());
            var chdFile = context.GameFileRepository.GetByRelativePath(
                collection.Id,
                CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(chdPath)));
            var cueFile = context.GameFileRepository.GetByRelativePath(
                collection.Id,
                CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(cuePath)));
            Assert.NotNull(chdFile);
            Assert.NotNull(cueFile);
            Assert.Null(chdFile.Sha1);
            Assert.NotNull(cueFile.Sha1);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_skips_hash_for_files_larger_than_threshold_when_enabled()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var threshold = 1024L;
        var largePath = Path.Combine(workspace, "large.chd");
        await using (var stream = File.Create(largePath))
        {
            stream.SetLength(threshold + 1);
        }

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath, options =>
            {
                options.SkipHashForLargeFiles = true;
                options.LargeFileHashThresholdBytes = threshold;
            });
            var platform = context.PlatformService.CreatePlatform("Sega CD", "segacd");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);

            var collection = Assert.Single(context.CollectionService.GetAllCollections());
            var largeFile = context.GameFileRepository.GetByRelativePath(
                collection.Id,
                CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(largePath)));
            Assert.NotNull(largeFile);
            Assert.Null(largeFile.Sha1);
            Assert.Equal(threshold + 1, largeFile.Size);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_skips_archive_container_hash_by_default()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var zipPath = Path.Combine(workspace, "packed.zip");
        await File.WriteAllBytesAsync(zipPath, CreateZipContaining("inner.nes", [0x01, 0x02, 0x03, 0x04]));

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);

            var collection = Assert.Single(context.CollectionService.GetAllCollections());
            var relativeZip = CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(zipPath));
            var archiveFile = context.GameFileRepository.GetByRelativePath(collection.Id, relativeZip);
            Assert.NotNull(archiveFile);
            Assert.Null(archiveFile.Sha1);

            var entries = context.GameFileRepository.GetArchiveEntries(archiveFile.Id);
            Assert.Single(entries);
            Assert.NotNull(entries[0].Sha1);

            var libraryEntries = context.LibraryService.GetPlatformLibrary(platform.Id);
            var libraryEntry = Assert.Single(libraryEntries);
            Assert.Equal(entries[0].Sha1, libraryEntry.Sha1);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_hashes_archive_container_on_rescan_when_option_enabled()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var zipPath = Path.Combine(workspace, "packed.zip");
        await File.WriteAllBytesAsync(zipPath, CreateZipContaining("inner.nes", [0x01, 0x02, 0x03, 0x04]));

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);

            var collection = Assert.Single(context.CollectionService.GetAllCollections());
            var relativeZip = CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(zipPath));
            var archiveFile = context.GameFileRepository.GetByRelativePath(collection.Id, relativeZip);
            Assert.NotNull(archiveFile);
            Assert.Null(archiveFile.Sha1);

            var globalOptionsService = new GlobalOptionsService(new GlobalOptionsRepository(new SqliteConnectionFactory(databasePath)));
            var options = globalOptionsService.GetOptions();
            options.SkipHashForArchiveContainers = false;
            globalOptionsService.SaveOptions(options);

            await context.ScanService.ScanPlatformAsync(platform.Id);

            archiveFile = context.GameFileRepository.GetByRelativePath(collection.Id, relativeZip);
            Assert.NotNull(archiveFile);
            Assert.False(string.IsNullOrEmpty(archiveFile.Sha1));
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_reuses_cached_archive_entries_on_rescan()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var zipPath = Path.Combine(workspace, "packed.zip");
        await File.WriteAllBytesAsync(zipPath, CreateZipContaining("inner.nes", [0x01, 0x02, 0x03, 0x04]));

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);
            var result = await context.ScanService.ScanPlatformAsync(platform.Id);

            Assert.Equal(1, result.FilesDiscovered);
            Assert.Equal(1, result.FilesUnchanged);
            Assert.Equal(1, result.ArchiveEntriesFound);
            Assert.Equal(0, result.FilesUpdated);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_discovers_all_files_when_scanning_in_parallel()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        for (var index = 0; index < 8; index++)
        {
            await File.WriteAllBytesAsync(Path.Combine(workspace, $"game-{index}.nes"), [(byte)index]);
        }

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath, options =>
            {
                options.ScanParallelism = 4;
            });
            var platform = context.PlatformService.CreatePlatform("Nintendo NES", "nes");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            var result = await context.ScanService.ScanPlatformAsync(platform.Id);

            Assert.Equal(8, result.FilesDiscovered);
            Assert.Equal(8, result.FilesAdded);

            var files = context.GameFileRepository.GetByPlatformId(platform.Id);
            Assert.Equal(8, files.Count);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_hashes_inner_bin_rom_in_zip_despite_extension_skip_list()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var zipPath = Path.Combine(workspace, "game.zip");
        await File.WriteAllBytesAsync(zipPath, CreateZipContaining("game.bin", [0x01, 0x02, 0x03, 0x04]));

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Atari 2600", "a2600");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);

            var collection = Assert.Single(context.CollectionService.GetAllCollections());
            var relativeZip = CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(zipPath));
            var archiveFile = context.GameFileRepository.GetByRelativePath(collection.Id, relativeZip);
            Assert.NotNull(archiveFile);

            var entries = context.GameFileRepository.GetArchiveEntries(archiveFile.Id);
            var entry = Assert.Single(entries);
            Assert.Equal("game.bin", entry.InnerPath);
            Assert.NotNull(entry.Sha1);

            var libraryEntry = Assert.Single(context.LibraryService.GetPlatformLibrary(platform.Id));
            Assert.Equal(entry.Sha1, libraryEntry.Sha1);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_hashes_inner_bin_rom_in_7z_despite_extension_skip_list()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var sevenZipPath = Path.Combine(workspace, "game.7z");
        await File.WriteAllBytesAsync(sevenZipPath, await File.ReadAllBytesAsync(GetTestDataPath("game.7z")));

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Atari 2600", "a2600");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);

            var collection = Assert.Single(context.CollectionService.GetAllCollections());
            var relativePath = CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(sevenZipPath));
            var archiveFile = context.GameFileRepository.GetByRelativePath(collection.Id, relativePath);
            Assert.NotNull(archiveFile);

            var entries = context.GameFileRepository.GetArchiveEntries(archiveFile.Id);
            var entry = Assert.Single(entries);
            Assert.Equal("game.bin", entry.InnerPath);
            Assert.NotNull(entry.Sha1);

            var libraryEntry = Assert.Single(context.LibraryService.GetPlatformLibrary(platform.Id));
            Assert.Equal(entry.Sha1, libraryEntry.Sha1);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_rehashes_archive_when_inner_hashes_are_missing()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var zipPath = Path.Combine(workspace, "game.zip");
        await File.WriteAllBytesAsync(zipPath, CreateZipContaining("game.bin", [0x01, 0x02, 0x03, 0x04]));

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Atari 2600", "a2600");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            await context.ScanService.ScanPlatformAsync(platform.Id);

            var collection = Assert.Single(context.CollectionService.GetAllCollections());
            var relativeZip = CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(zipPath));
            var archiveFile = context.GameFileRepository.GetByRelativePath(collection.Id, relativeZip);
            Assert.NotNull(archiveFile);

            ClearArchiveEntryHashes(databasePath, archiveFile.Id);

            await context.ScanService.ScanPlatformAsync(platform.Id);

            var entries = context.GameFileRepository.GetArchiveEntries(archiveFile.Id);
            Assert.NotNull(Assert.Single(entries).Sha1);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_discovers_vectrex_vec_files_without_systeminfo()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-scan-vectrex-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var romPath = Path.Combine(workspace, "Armor Attack (1982).vec");
        await File.WriteAllBytesAsync(romPath, [0x01, 0x02, 0x03, 0x04]);

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("GCE Vectrex", "vectrex");
            TestCollectionHelper.RegisterCollectionRoot(context.CollectionService, platform.Id, workspace);

            var result = await context.ScanService.ScanPlatformAsync(platform.Id);

            Assert.Equal(1, result.FilesDiscovered);
            Assert.Equal(1, result.FilesAdded);

            var collection = Assert.Single(context.CollectionService.GetAllCollections());
            var relativeRom = CollectionPathResolver.ToRelativePath(collection.RootPath, Path.GetFullPath(romPath));
            Assert.NotNull(context.GameFileRepository.GetByRelativePath(collection.Id, relativeRom));
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_uses_systeminfo_from_other_mapped_collection_when_folder_has_none()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspaceRoot = Path.Combine(Path.GetTempPath(), $"romerator-scan-vectrex-fallback-{Guid.NewGuid():N}");
        var launchboxFolder = Path.Combine(workspaceRoot, "launchbox");
        var ayNThorFolder = Path.Combine(workspaceRoot, "ayn");
        Directory.CreateDirectory(launchboxFolder);
        Directory.CreateDirectory(ayNThorFolder);

        await File.WriteAllBytesAsync(Path.Combine(launchboxFolder, "Armor Attack (1982).vec"), [0x01, 0x02]);
        await File.WriteAllTextAsync(
            Path.Combine(ayNThorFolder, "systeminfo.txt"),
            """
            Supported file extensions:
            .vec .VEC
            """);

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath, options =>
            {
                options.UseSystemInfoScanExtensions = true;
            });
            var platform = context.PlatformService.CreatePlatform("Unknown Platform", "unknown-platform");
            var launchbox = context.CollectionService.CreateCollection("Launchbox", launchboxFolder);
            var ayNThor = context.CollectionService.CreateCollection("AYN Thor", ayNThorFolder);
            context.CollectionService.AddPlatformFolder(launchbox.Id, platform.Id, ".");
            context.CollectionService.AddPlatformFolder(ayNThor.Id, platform.Id, ".");

            var result = await context.ScanService.ScanCollectionAsync(launchbox.Id);

            Assert.Equal(1, result.FilesDiscovered);
            Assert.Equal(1, result.FilesAdded);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspaceRoot);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_ignores_systeminfo_when_global_option_disabled()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspaceRoot = Path.Combine(Path.GetTempPath(), $"romerator-scan-systeminfo-disabled-{Guid.NewGuid():N}");
        var launchboxFolder = Path.Combine(workspaceRoot, "launchbox");
        var ayNThorFolder = Path.Combine(workspaceRoot, "ayn");
        Directory.CreateDirectory(launchboxFolder);
        Directory.CreateDirectory(ayNThorFolder);

        await File.WriteAllBytesAsync(Path.Combine(launchboxFolder, "custom.vecxonly"), [0x01, 0x02]);
        await File.WriteAllTextAsync(
            Path.Combine(ayNThorFolder, "systeminfo.txt"),
            """
            Supported file extensions:
            .vecxonly .VECXONLY
            """);

        try
        {
            var context = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = context.PlatformService.CreatePlatform("Unknown Platform", "unknown-platform");
            var launchbox = context.CollectionService.CreateCollection("Launchbox", launchboxFolder);
            var ayNThor = context.CollectionService.CreateCollection("AYN Thor", ayNThorFolder);
            context.CollectionService.AddPlatformFolder(launchbox.Id, platform.Id, ".");
            context.CollectionService.AddPlatformFolder(ayNThor.Id, platform.Id, ".");

            var result = await context.ScanService.ScanCollectionAsync(launchbox.Id);

            Assert.Equal(0, result.FilesDiscovered);
            Assert.Equal(0, result.FilesAdded);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspaceRoot);
        }
    }

    private static byte[] CreateZipContaining(string entryName, byte[] content)
    {
        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(entryName);
            using var entryStream = entry.Open();
            entryStream.Write(content);
        }

        return memoryStream.ToArray();
    }

    private static string GetTestDataPath(string fileName) =>
        Path.Combine(AppContext.BaseDirectory, "TestData", fileName);

    private static void ClearArchiveEntryHashes(string databasePath, long containerFileId)
    {
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={databasePath}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE archive_entries SET sha1 = NULL WHERE container_file_id = $containerFileId;";
        command.Parameters.AddWithValue("$containerFileId", containerFileId);
        command.ExecuteNonQuery();
    }
}

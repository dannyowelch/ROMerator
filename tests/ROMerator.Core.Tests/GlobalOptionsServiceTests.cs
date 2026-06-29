using ROMerator.Core.Options;
using ROMerator.Data;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Tests;

public class GlobalOptionsServiceTests
{
    [Fact]
    public void GetOptions_returns_defaults_when_unset()
    {
        var databasePath = CreateTempDatabasePath();

        try
        {
            var service = CreateService(databasePath);
            var options = service.GetOptions();

            Assert.True(options.SkipHashForLargeFiles);
            Assert.Equal(GlobalOptions.DefaultLargeFileHashThresholdBytes, options.LargeFileHashThresholdBytes);
            Assert.True(options.SkipHashForExtensions);
            Assert.Equal(GlobalOptions.DefaultSkipHashExtensions, options.SkipHashExtensions);
            Assert.False(options.SkipHashForArchiveContainers);
            Assert.Equal(GlobalOptions.DefaultScanParallelism, options.ScanParallelism);
            Assert.Equal(GlobalOptions.ResolveAutomaticScanParallelism(), options.ResolveScanParallelism());
            Assert.False(options.UseSystemInfoScanExtensions);
        }
        finally
        {
            CleanupDatabase(databasePath);
        }
    }

    [Fact]
    public void SaveOptions_persists_and_round_trips()
    {
        var databasePath = CreateTempDatabasePath();

        try
        {
            var service = CreateService(databasePath);
            var options = new GlobalOptions
            {
                SkipHashForLargeFiles = false,
                LargeFileHashThresholdBytes = 2L * 1024 * 1024 * 1024,
                SkipHashForExtensions = true,
                SkipHashExtensions = "chd, iso",
                SkipHashForArchiveContainers = false,
                ScanParallelism = 8,
                UseSystemInfoScanExtensions = true
            };

            service.SaveOptions(options);
            var loaded = service.GetOptions();

            Assert.False(loaded.SkipHashForLargeFiles);
            Assert.Equal(2L * 1024 * 1024 * 1024, loaded.LargeFileHashThresholdBytes);
            Assert.True(loaded.SkipHashForExtensions);
            Assert.Equal("chd, iso", loaded.SkipHashExtensions);
            Assert.False(loaded.SkipHashForArchiveContainers);
            Assert.Equal(8, loaded.ScanParallelism);
            Assert.True(loaded.UseSystemInfoScanExtensions);
        }
        finally
        {
            CleanupDatabase(databasePath);
        }
    }

    [Theory]
    [InlineData(true, true, 1024, 1025, ".nes", false)]
    [InlineData(true, true, 1024, 1025, ".chd", false)]
    [InlineData(true, true, 1024, 512, ".nes", true)]
    [InlineData(true, true, 1024, 512, ".CHD", false)]
    [InlineData(false, true, 1024, 2048, ".chd", false)]
    [InlineData(false, false, 1024, 2048, ".chd", true)]
    public void ShouldHash_respects_threshold_extension_and_toggle(
        bool skipHashForLargeFiles,
        bool skipHashForExtensions,
        long thresholdBytes,
        long fileSizeBytes,
        string extension,
        bool expected)
    {
        var options = new GlobalOptions
        {
            SkipHashForLargeFiles = skipHashForLargeFiles,
            LargeFileHashThresholdBytes = thresholdBytes,
            SkipHashForExtensions = skipHashForExtensions,
            SkipHashExtensions = GlobalOptions.DefaultSkipHashExtensions
        };

        var skipExtensions = SkipHashExtensionsParser.Parse(options.SkipHashExtensions);
        Assert.Equal(expected, options.ShouldHash(fileSizeBytes, extension, skipExtensions));
    }

    [Theory]
    [InlineData(1024, true)]
    [InlineData(6L * 1024 * 1024 * 1024, false)]
    public void ShouldHashArchiveInnerEntry_respects_only_size_threshold(long fileSizeBytes, bool expected)
    {
        var options = new GlobalOptions
        {
            SkipHashForLargeFiles = true,
            LargeFileHashThresholdBytes = 4L * 1024 * 1024 * 1024,
            SkipHashForExtensions = true,
            SkipHashExtensions = "bin"
        };

        Assert.Equal(expected, options.ShouldHashArchiveInnerEntry(fileSizeBytes));
        Assert.False(options.ShouldHash(fileSizeBytes, ".bin"));
    }

    [Fact]
    public void ResolveScanParallelism_automatic_uses_half_of_logical_processors()
    {
        var options = new GlobalOptions { ScanParallelism = 0 };

        Assert.Equal(Math.Max(1, Environment.ProcessorCount / 2), options.ResolveScanParallelism());
    }

    [Fact]
    public void NormalizeList_deduplicates_and_normalizes_extensions()
    {
        Assert.Equal("bin, chd, iso", SkipHashExtensionsParser.NormalizeList(".CHD, bin ,chd, ISO"));
    }

    private static GlobalOptionsService CreateService(string databasePath)
    {
        var repository = new GlobalOptionsRepository(new SqliteConnectionFactory(databasePath));
        return new GlobalOptionsService(repository);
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

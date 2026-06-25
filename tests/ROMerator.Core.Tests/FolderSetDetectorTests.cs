using ROMerator.Core.Scanning;
using ROMerator.Data.Entities;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Tests;

public class FolderSetDetectorTests
{
    [Fact]
    public void Detect_groups_files_in_subdirectory_of_scan_root()
    {
        var scanRoot = @"D:\Roms";
        var gameFolder = Path.Combine(scanRoot, "Panzer Dragoon (USA)");
        var files = new List<PlatformGameFile>
        {
            CreateFile(1, Path.Combine(gameFolder, "game.cue"), ".cue", scanRoot),
            CreateFile(2, Path.Combine(gameFolder, "game.bin"), ".bin", scanRoot),
            CreateFile(3, Path.Combine(gameFolder, "cover.jpg"), ".jpg", scanRoot)
        };

        var candidates = FolderSetDetector.Detect(
            files,
            new Dictionary<long, string> { [10] = scanRoot },
            new HashSet<long>());

        Assert.Single(candidates);
        Assert.Equal("Panzer Dragoon (USA)", candidates[0].DisplayTitle);
        Assert.Equal(3, candidates[0].MemberFiles.Count);
    }

    [Fact]
    public void Detect_ignores_files_directly_in_scan_root()
    {
        var scanRoot = @"D:\Roms";
        var files = new List<PlatformGameFile>
        {
            CreateFile(1, Path.Combine(scanRoot, "game.cue"), ".cue", scanRoot),
            CreateFile(2, Path.Combine(scanRoot, "game.bin"), ".bin", scanRoot)
        };

        var candidates = FolderSetDetector.Detect(
            files,
            new Dictionary<long, string> { [10] = scanRoot },
            new HashSet<long>());

        Assert.Empty(candidates);
    }

    private static PlatformGameFile CreateFile(long id, string absolutePath, string extension, string scanRoot)
    {
        return new PlatformGameFile
        {
            File = new GameFile
            {
                Id = id,
                PlatformId = 1,
                ScanLocationId = 10,
                AbsolutePath = absolutePath,
                Filename = Path.GetFileName(absolutePath),
                Extension = extension,
                Size = 100,
                MtimeUtc = DateTime.UtcNow
            },
            ScanLocationPath = scanRoot
        };
    }
}

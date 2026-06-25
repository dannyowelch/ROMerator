using ROMerator.Core.Collection;
using ROMerator.Core.RomCollections;
using ROMerator.Core.Scanning;
using ROMerator.Data.Entities;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Tests;

public class FolderSetDetectorTests
{
    [Fact]
    public void Detect_groups_files_in_subdirectory_of_scan_root()
    {
        var collection = new RomCollection
        {
            Id = 1,
            Name = "Test",
            RootPath = @"D:\Roms"
        };
        var scanRoot = @"D:\Roms";
        var gameFolder = Path.Combine(scanRoot, "Panzer Dragoon (USA)");
        var files = new List<PlatformGameFile>
        {
            CreateFile(1, Path.Combine(gameFolder, "game.cue"), ".cue", collection),
            CreateFile(2, Path.Combine(gameFolder, "game.bin"), ".bin", collection),
            CreateFile(3, Path.Combine(gameFolder, "cover.jpg"), ".jpg", collection)
        };

        var candidates = FolderSetDetector.Detect(
            collection,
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
        var collection = new RomCollection
        {
            Id = 1,
            Name = "Test",
            RootPath = @"D:\Roms"
        };
        var scanRoot = @"D:\Roms";
        var files = new List<PlatformGameFile>
        {
            CreateFile(1, Path.Combine(scanRoot, "game.cue"), ".cue", collection),
            CreateFile(2, Path.Combine(scanRoot, "game.bin"), ".bin", collection)
        };

        var candidates = FolderSetDetector.Detect(
            collection,
            files,
            new Dictionary<long, string> { [10] = scanRoot },
            new HashSet<long>());

        Assert.Empty(candidates);
    }

    private static PlatformGameFile CreateFile(long id, string absolutePath, string extension, RomCollection collection)
    {
        var relativePath = CollectionPathResolver.ToRelativePath(collection.RootPath, absolutePath);
        return new PlatformGameFile
        {
            File = new GameFile
            {
                Id = id,
                CollectionId = collection.Id,
                PlatformId = 1,
                CollectionPlatformFolderId = 10,
                RelativePath = relativePath,
                Filename = Path.GetFileName(absolutePath),
                Extension = extension,
                Size = 100,
                MtimeUtc = DateTime.UtcNow
            },
            CollectionName = collection.Name,
            CollectionRootPath = collection.RootPath
        };
    }
}

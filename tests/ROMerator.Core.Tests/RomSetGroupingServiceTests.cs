using System.IO.Compression;
using System.Text;
using ROMerator.Core.Scanning;
using ROMerator.Data.Enums;

namespace ROMerator.Core.Tests;

public class RomSetGroupingServiceTests
{
    [Fact]
    public async Task ScanPlatformAsync_groups_loose_cue_and_bin_in_subfolder()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = CreateWorkspace();

        var gameFolder = Path.Combine(workspace, "Panzer Dragoon (USA)");
        Directory.CreateDirectory(gameFolder);

        var cuePath = Path.Combine(gameFolder, "Panzer Dragoon.cue");
        var binPath = Path.Combine(gameFolder, "Panzer Dragoon.bin");
        await File.WriteAllTextAsync(cuePath, """
            FILE "Panzer Dragoon.bin" BINARY
              TRACK 01 MODE2/2352
                INDEX 01 00:00:00
            """);
        await File.WriteAllBytesAsync(binPath, [0x01, 0x02, 0x03, 0x04]);

        try
        {
            var services = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = services.PlatformService.CreatePlatform("Sega Saturn", "saturn");
            TestCollectionHelper.RegisterCollectionRoot(services.CollectionService, platform.Id, workspace);
            await services.ScanService.ScanPlatformAsync(platform.Id);

            var romSets = services.RomSetRepository.GetByPlatformId(platform.Id);
            Assert.Single(romSets);
            Assert.Equal(RomSetType.Folder, romSets[0].SetType);
            Assert.Equal("Panzer Dragoon (USA)", romSets[0].DisplayTitle);
            Assert.Equal(2, romSets[0].Members.Count);

            var library = services.LibraryService.GetPlatformLibrary(platform.Id);
            Assert.Single(library);
            Assert.Equal("Panzer Dragoon (USA)", library[0].GameTitle);
            Assert.Equal(RomSetType.Folder, library[0].RomSetType);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_groups_loose_m3u_and_disc_images()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = CreateWorkspace();

        var discsFolder = Path.Combine(workspace, ".m3u_discs");
        Directory.CreateDirectory(discsFolder);

        var disc1Path = Path.Combine(discsFolder, "Grandia II (USA) (Disc 1).chd");
        var disc2Path = Path.Combine(discsFolder, "Grandia II (USA) (Disc 2).chd");
        var m3uPath = Path.Combine(workspace, "Grandia II (USA).m3u");

        await File.WriteAllBytesAsync(disc1Path, [0x01, 0x02, 0x03, 0x04]);
        await File.WriteAllBytesAsync(disc2Path, [0x05, 0x06, 0x07, 0x08]);
        await File.WriteAllTextAsync(m3uPath, """
            #EXTM3U
            .m3u_discs/Grandia II (USA) (Disc 1).chd
            .m3u_discs/Grandia II (USA) (Disc 2).chd
            """);

        try
        {
            var services = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = services.PlatformService.CreatePlatform("Sega Dreamcast", "dreamcast");
            TestCollectionHelper.RegisterCollectionRoot(services.CollectionService, platform.Id, workspace);
            await services.ScanService.ScanPlatformAsync(platform.Id);

            var romSets = services.RomSetRepository.GetByPlatformId(platform.Id);
            Assert.Single(romSets);
            Assert.Equal(RomSetType.M3u, romSets[0].SetType);
            Assert.Equal("Grandia II (USA)", romSets[0].DisplayTitle);
            Assert.Equal(3, romSets[0].Members.Count);

            var library = services.LibraryService.GetPlatformLibrary(platform.Id);
            Assert.Single(library);
            Assert.Equal("Grandia II (USA)", library[0].GameTitle);
            Assert.Equal(RomSetType.M3u, library[0].RomSetType);
            Assert.Equal("Grandia II (USA).m3u", library[0].Filename);

            var members = services.LibraryService.GetSetMembers(romSets[0].Id);
            Assert.Contains(members, member => member.Filename == "Grandia II (USA).m3u" && member.Role == "primary");
            Assert.Contains(members, member => member.Filename == "Grandia II (USA) (Disc 1).chd" && member.Role == "member");
            Assert.Contains(members, member => member.Filename == "Grandia II (USA) (Disc 2).chd" && member.Role == "member");
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    [Fact]
    public async Task ScanPlatformAsync_groups_cue_and_iso_inside_zip()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = CreateWorkspace();

        const string cueContent = """
            FILE "Panzer Dragoon.iso" BINARY
              TRACK 01 MODE2/2352
                INDEX 01 00:00:00
            """;

        var zipPath = Path.Combine(workspace, "Panzer Dragoon (USA).zip");
        await File.WriteAllBytesAsync(
            zipPath,
            CreateZip(
                ("Panzer Dragoon (USA)/Panzer Dragoon.cue", Encoding.UTF8.GetBytes(cueContent)),
                ("Panzer Dragoon (USA)/Panzer Dragoon.iso", [0x01, 0x02, 0x03, 0x04])));

        try
        {
            var services = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = services.PlatformService.CreatePlatform("Sega Saturn", "saturn");
            TestCollectionHelper.RegisterCollectionRoot(services.CollectionService, platform.Id, workspace);
            await services.ScanService.ScanPlatformAsync(platform.Id);

            var romSets = services.RomSetRepository.GetByPlatformId(platform.Id);
            Assert.Single(romSets);
            Assert.Equal(RomSetType.Archive, romSets[0].SetType);
            Assert.Equal("Panzer Dragoon (USA)", romSets[0].DisplayTitle);

            var library = services.LibraryService.GetPlatformLibrary(platform.Id);
            Assert.Single(library);
            Assert.Equal("Panzer Dragoon (USA)", library[0].GameTitle);
            Assert.Equal(RomSetType.Archive, library[0].RomSetType);
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }

    private static byte[] CreateZip(params (string Name, byte[] Content)[] entries)
    {
        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = archive.CreateEntry(name);
                using var entryStream = entry.Open();
                entryStream.Write(content);
            }
        }

        return memoryStream.ToArray();
    }

    private static string CreateWorkspace()
    {
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-romset-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);
        return workspace;
    }
}

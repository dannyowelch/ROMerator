using ROMerator.Core.Options;
using ROMerator.Core.Platforms;
using ROMerator.Core.RomSets;
using ROMerator.Core.Scanning;
using ROMerator.Data.Enums;

namespace ROMerator.Core.Tests;

public class RomSetManagementServiceTests
{
    [Fact]
    public async Task CreateManualFolderSet_groups_selected_loose_files()
    {
        var databasePath = TestCollectionHelper.CreateTempDatabasePath();
        var workspace = Path.Combine(Path.GetTempPath(), $"romerator-manual-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);

        var firstPath = Path.Combine(workspace, "game-a.bin");
        var secondPath = Path.Combine(workspace, "game-b.bin");
        await File.WriteAllBytesAsync(firstPath, [0x01]);
        await File.WriteAllBytesAsync(secondPath, [0x02]);

        try
        {
            var services = TestCollectionHelper.CreateScanContext(databasePath);
            var platform = services.PlatformService.CreatePlatform("Sony PlayStation", "psx");
            TestCollectionHelper.RegisterCollectionRoot(services.CollectionService, platform.Id, workspace);
            await services.ScanService.ScanPlatformAsync(platform.Id);

            var files = services.GameFileRepository.GetByPlatformId(platform.Id);
            var fileIds = files.Select(item => item.File.Id).ToList();

            var setId = services.ManagementService.CreateManualFolderSet(platform.Id, fileIds);
            var members = services.RomSetRepository.GetMemberDetails(setId);

            Assert.Equal(2, members.Count);
            Assert.All(members, member => Assert.Equal(RomSetSource.Manual, services.RomSetRepository.GetById(setId)!.Source));
        }
        finally
        {
            TestCollectionHelper.Cleanup(databasePath, workspace);
        }
    }
}

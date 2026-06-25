using ROMerator.Core.Scanning;
using ROMerator.Data.Entities;

namespace ROMerator.Core.Tests;

public class RomSetTitleResolverTests
{
    [Fact]
    public void ResolveLooseCueSet_uses_parent_folder_when_not_at_scan_root()
    {
        var cueFile = new GameFile
        {
            Id = 1,
            CollectionId = 1,
            PlatformId = 1,
            CollectionPlatformFolderId = 1,
            RelativePath = "Panzer Dragoon (USA)/Panzer Dragoon.cue",
            Filename = "Panzer Dragoon.cue",
            Extension = ".cue",
            Size = 100,
            MtimeUtc = DateTime.UtcNow
        };

        var title = RomSetTitleResolver.ResolveLooseCueSet(cueFile, @"D:\ScanRoot", @"D:\ScanRoot");

        Assert.Equal("Panzer Dragoon (USA)", title);
    }

    [Fact]
    public void ResolveLooseCueSet_uses_cue_filename_at_scan_root()
    {
        var cueFile = new GameFile
        {
            Id = 1,
            CollectionId = 1,
            PlatformId = 1,
            CollectionPlatformFolderId = 1,
            RelativePath = "Panzer Dragoon.cue",
            Filename = "Panzer Dragoon.cue",
            Extension = ".cue",
            Size = 100,
            MtimeUtc = DateTime.UtcNow
        };

        var title = RomSetTitleResolver.ResolveLooseCueSet(cueFile, @"D:\ScanRoot", @"D:\ScanRoot");

        Assert.Equal("Panzer Dragoon", title);
    }

    [Fact]
    public void ResolveArchiveCueSet_uses_inner_folder_name()
    {
        var title = RomSetTitleResolver.ResolveArchiveCueSet(
            "ignored.zip",
            "Panzer Dragoon (USA)/Panzer Dragoon.cue");

        Assert.Equal("Panzer Dragoon (USA)", title);
    }

    [Fact]
    public void ResolveArchiveCueSet_uses_container_filename_when_cue_at_archive_root()
    {
        var title = RomSetTitleResolver.ResolveArchiveCueSet(
            "Panzer Dragoon (USA).7z",
            "Panzer Dragoon.cue");

        Assert.Equal("Panzer Dragoon (USA)", title);
    }
}

using ROMerator.Core.RomCollections;

namespace ROMerator.Core.Tests;

public class CollectionPathResolverTests
{
    [Fact]
    public void ToRelativePath_and_ResolveAbsolutePath_round_trip()
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "romerator-path-test"));
        var absolute = Path.Combine(root, "nes", "Mario.nes");

        var relative = CollectionPathResolver.ToRelativePath(root, absolute);
        var resolved = CollectionPathResolver.ResolveAbsolutePath(root, relative);

        Assert.Equal("nes/Mario.nes", relative);
        Assert.Equal(Path.GetFullPath(absolute), resolved);
    }

    [Fact]
    public void UpdateRootPath_preserves_relative_paths()
    {
        var oldRoot = @"D:\ROMs";
        var newRoot = @"E:\ROMs";
        var relative = "snes/Chrono Trigger.snes";

        var oldAbsolute = CollectionPathResolver.ResolveAbsolutePath(oldRoot, relative);
        var newAbsolute = CollectionPathResolver.ResolveAbsolutePath(newRoot, relative);

        Assert.EndsWith(relative.Replace('/', Path.DirectorySeparatorChar), oldAbsolute);
        Assert.StartsWith(newRoot, newAbsolute, StringComparison.OrdinalIgnoreCase);
    }
}

using ROMerator.Core.RomCollections;
using ROMerator.Data.Entities;

namespace ROMerator.Core.Scanning;

public static class RomSetTitleResolver
{
    public static string ResolveLooseCueSet(GameFile cueFile, string? scanRootPath, string collectionRootPath)
    {
        var cueAbsolutePath = CollectionPathResolver.ResolveAbsolutePath(collectionRootPath, cueFile.RelativePath);
        var cueDirectory = Path.GetDirectoryName(cueAbsolutePath);
        if (!string.IsNullOrWhiteSpace(cueDirectory)
            && !string.IsNullOrWhiteSpace(scanRootPath)
            && !PathsEqual(cueDirectory, scanRootPath))
        {
            var folderName = Path.GetFileName(cueDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (!string.IsNullOrWhiteSpace(folderName))
            {
                return folderName;
            }
        }

        return Path.GetFileNameWithoutExtension(cueFile.Filename);
    }

    public static string ResolveLooseM3uSet(GameFile m3uFile, string? scanRootPath, string collectionRootPath)
    {
        var m3uAbsolutePath = CollectionPathResolver.ResolveAbsolutePath(collectionRootPath, m3uFile.RelativePath);
        var m3uDirectory = Path.GetDirectoryName(m3uAbsolutePath);
        if (!string.IsNullOrWhiteSpace(m3uDirectory)
            && !string.IsNullOrWhiteSpace(scanRootPath)
            && !PathsEqual(m3uDirectory, scanRootPath))
        {
            var folderName = Path.GetFileName(m3uDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (!string.IsNullOrWhiteSpace(folderName))
            {
                return folderName;
            }
        }

        return Path.GetFileNameWithoutExtension(m3uFile.Filename);
    }

    public static string ResolveArchiveCueSet(string containerFilename, string cueInnerPath)
    {
        var normalizedCue = cueInnerPath.Replace('\\', '/');
        var cueDirectory = Path.GetDirectoryName(normalizedCue)?.Replace('\\', '/');
        if (!string.IsNullOrWhiteSpace(cueDirectory) && cueDirectory != ".")
        {
            var folderName = Path.GetFileName(cueDirectory.TrimEnd('/'));
            if (!string.IsNullOrWhiteSpace(folderName))
            {
                return folderName;
            }
        }

        return Path.GetFileNameWithoutExtension(containerFilename);
    }

    private static bool PathsEqual(string left, string right)
    {
        var normalizedLeft = Path.GetFullPath(left)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var normalizedRight = Path.GetFullPath(right)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return string.Equals(normalizedLeft, normalizedRight, StringComparison.OrdinalIgnoreCase);
    }
}

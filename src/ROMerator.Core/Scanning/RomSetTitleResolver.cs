using ROMerator.Data.Entities;

namespace ROMerator.Core.Scanning;

public static class RomSetTitleResolver
{
    public static string ResolveLooseCueSet(GameFile cueFile, string? scanLocationPath)
    {
        var cueDirectory = Path.GetDirectoryName(cueFile.AbsolutePath);
        if (!string.IsNullOrWhiteSpace(cueDirectory)
            && !string.IsNullOrWhiteSpace(scanLocationPath)
            && !PathsEqual(cueDirectory, scanLocationPath))
        {
            var folderName = Path.GetFileName(cueDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (!string.IsNullOrWhiteSpace(folderName))
            {
                return folderName;
            }
        }

        return Path.GetFileNameWithoutExtension(cueFile.Filename);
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

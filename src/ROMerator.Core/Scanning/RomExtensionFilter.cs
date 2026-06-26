namespace ROMerator.Core.Scanning;

public static class RomExtensionFilter
{
    private static readonly HashSet<string> ArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip",
        ".7z"
    };

    private static readonly HashSet<string> RomExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".32x", ".3ds", ".a26", ".a52", ".a78", ".bin", ".chd", ".cue", ".gb", ".gba", ".gbc",
        ".m3u",
        ".gc", ".gen", ".gg", ".gdi", ".iso", ".lnx", ".md", ".mds", ".n64", ".nds", ".nes",
        ".ngc", ".ngp", ".pce", ".rom", ".sfc", ".smc", ".smd", ".sms", ".srm", ".vb", ".v64",
        ".wad", ".wbfs", ".wua", ".z64"
    };

    public static bool IsArchive(string path) =>
        ArchiveExtensions.Contains(Path.GetExtension(path));

    public static bool ShouldScanFile(string path)
    {
        var fileName = Path.GetFileName(path);
        if (string.IsNullOrEmpty(fileName) || fileName.StartsWith('.'))
        {
            return false;
        }

        if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)
            || fileName.Equals("thumbs.db", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var extension = Path.GetExtension(path);
        return ArchiveExtensions.Contains(extension) || RomExtensions.Contains(extension);
    }

    public static bool ShouldScanArchiveEntry(string innerPath)
    {
        var normalized = innerPath.Replace('\\', '/');
        if (normalized.Split('/').Any(segment => segment.Equals("__MACOSX", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var fileName = Path.GetFileName(normalized);
        if (string.IsNullOrEmpty(fileName) || fileName.StartsWith('.'))
        {
            return false;
        }

        return RomExtensions.Contains(Path.GetExtension(normalized));
    }

    public static bool ShouldSkipDirectory(string directoryPath)
    {
        var name = Path.GetFileName(directoryPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return name.Equals("__MACOSX", StringComparison.OrdinalIgnoreCase)
            || name.Equals("$RECYCLE.BIN", StringComparison.OrdinalIgnoreCase)
            || name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase);
    }
}

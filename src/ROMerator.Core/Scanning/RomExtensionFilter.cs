using ROMerator.Core.Options;

using ROMerator.Data.Seeding;

namespace ROMerator.Core.Scanning;

public sealed class RomExtensionFilter
{
    public static IReadOnlyList<string> DefaultRomExtensionNames => EsDeSystemCatalog.FallbackScanExtensions;

    public static IReadOnlyList<string> DefaultArchiveExtensionNames { get; } = ["zip", "7z"];

    public static RomExtensionFilter Default { get; } = new(DefaultRomExtensionNames);

    private readonly HashSet<string> _archiveExtensions;
    private readonly HashSet<string> _romExtensions;

    public RomExtensionFilter(IEnumerable<string> romExtensions, IEnumerable<string>? archiveExtensions = null)
    {
        _romExtensions = BuildExtensionSet(romExtensions);
        _archiveExtensions = BuildExtensionSet(archiveExtensions ?? DefaultArchiveExtensionNames);
    }

    public bool IsArchive(string path) =>
        _archiveExtensions.Contains(Path.GetExtension(path));

    public bool ShouldScanFile(string path)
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
        return _archiveExtensions.Contains(extension) || _romExtensions.Contains(extension);
    }

    public bool ShouldScanArchiveEntry(string innerPath)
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

        return _romExtensions.Contains(Path.GetExtension(normalized));
    }

    public static bool ShouldSkipDirectory(string directoryPath)
    {
        var name = Path.GetFileName(directoryPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return name.Equals("__MACOSX", StringComparison.OrdinalIgnoreCase)
            || name.Equals("$RECYCLE.BIN", StringComparison.OrdinalIgnoreCase)
            || name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase);
    }

    private static HashSet<string> BuildExtensionSet(IEnumerable<string> extensions)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var extension in extensions)
        {
            var normalized = SkipHashExtensionsParser.NormalizeExtension(extension);
            if (string.IsNullOrEmpty(normalized))
            {
                continue;
            }

            set.Add("." + normalized);
        }

        return set;
    }
}

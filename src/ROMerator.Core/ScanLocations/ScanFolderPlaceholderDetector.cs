namespace ROMerator.Core.ScanLocations;

public static class ScanFolderPlaceholderDetector
{
    private static readonly HashSet<string> MetadataOnlyFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "systeminfo.txt",
        "es-de.txt",
        ".gitkeep",
        "readme.txt",
        "readme.md",
        "desktop.ini",
        "thumbs.db"
    };

    public static bool IsPlaceholderFolder(string folderPath)
    {
        if (!Directory.Exists(folderPath))
        {
            return true;
        }

        foreach (var filePath in Directory.EnumerateFiles(folderPath, "*", SearchOption.AllDirectories))
        {
            if (!IsMetadataOnlyFile(Path.GetFileName(filePath)))
            {
                return false;
            }
        }

        return true;
    }

    public static string? DescribePlaceholder(string folderPath)
    {
        if (!Directory.Exists(folderPath))
        {
            return "Folder not found";
        }

        var fileNames = Directory.EnumerateFiles(folderPath, "*", SearchOption.AllDirectories)
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (fileNames.Count == 0)
        {
            return "Empty folder";
        }

        if (!fileNames.All(IsMetadataOnlyFile))
        {
            return null;
        }

        return fileNames.Any(name =>
                name is not null && name.Equals("systeminfo.txt", StringComparison.OrdinalIgnoreCase))
            ? "ES-DE placeholder (systeminfo.txt only)"
            : "Metadata only";
    }

    private static bool IsMetadataOnlyFile(string? fileName) =>
        !string.IsNullOrWhiteSpace(fileName) && MetadataOnlyFileNames.Contains(fileName);
}

namespace ROMerator.Core.Scanning;

public static class M3uPlaylistParser
{
    public static IReadOnlyList<string> ParseReferencedFiles(string m3uContent)
    {
        if (string.IsNullOrWhiteSpace(m3uContent))
        {
            return [];
        }

        var referenced = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rawLine in m3uContent.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (seen.Add(line))
            {
                referenced.Add(line);
            }
        }

        return referenced;
    }

    public static string ResolveCompanionPath(string m3uPath, string referencedFile)
    {
        var m3uDirectory = Path.GetDirectoryName(m3uPath)
            ?? throw new ArgumentException("M3U path must include a directory.", nameof(m3uPath));

        var normalizedReference = referencedFile.Replace('/', Path.DirectorySeparatorChar)
            .Replace('\\', Path.DirectorySeparatorChar);
        return Path.GetFullPath(Path.Combine(m3uDirectory, normalizedReference));
    }
}

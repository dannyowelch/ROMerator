using System.Text.RegularExpressions;

namespace ROMerator.Core.Scanning;

public static class CueSheetParser
{
    private static readonly Regex QuotedFilePattern = new(
        @"^\s*FILE\s+""([^""]+)""",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Multiline);

    private static readonly Regex UnquotedFilePattern = new(
        @"^\s*FILE\s+(\S+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Multiline);

    public static IReadOnlyList<string> ParseReferencedFiles(string cueContent)
    {
        if (string.IsNullOrWhiteSpace(cueContent))
        {
            return [];
        }

        var referenced = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in QuotedFilePattern.Matches(cueContent))
        {
            AddReferencedFile(referenced, seen, match.Groups[1].Value);
        }

        foreach (Match match in UnquotedFilePattern.Matches(cueContent))
        {
            var value = match.Groups[1].Value;
            if (value.StartsWith('"'))
            {
                continue;
            }

            AddReferencedFile(referenced, seen, value);
        }

        return referenced;
    }

    public static string ResolveCompanionPath(string cuePath, string referencedFile)
    {
        var cueDirectory = Path.GetDirectoryName(cuePath)
            ?? throw new ArgumentException("Cue path must include a directory.", nameof(cuePath));

        var normalizedReference = referencedFile.Replace('/', Path.DirectorySeparatorChar)
            .Replace('\\', Path.DirectorySeparatorChar);
        return Path.GetFullPath(Path.Combine(cueDirectory, normalizedReference));
    }

    public static string ResolveArchiveCompanionPath(string cueInnerPath, string referencedFile)
    {
        var normalizedCue = cueInnerPath.Replace('\\', '/');
        var cueDirectory = Path.GetDirectoryName(normalizedCue)?.Replace('\\', '/');
        var normalizedReference = referencedFile.Replace('\\', '/');

        if (string.IsNullOrEmpty(cueDirectory) || cueDirectory == ".")
        {
            return normalizedReference.TrimStart('/');
        }

        return $"{cueDirectory}/{normalizedReference}".Replace('\\', '/');
    }

    private static void AddReferencedFile(List<string> referenced, HashSet<string> seen, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var trimmed = value.Trim();
        if (seen.Add(trimmed))
        {
            referenced.Add(trimmed);
        }
    }
}

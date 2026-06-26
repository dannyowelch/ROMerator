using ROMerator.Core.Options;

namespace ROMerator.Core.Scanning;

public static class SystemInfoParser
{
    private const string ExtensionsHeader = "Supported file extensions:";

    public static bool TryReadExtensions(string path, out IReadOnlyList<string> extensions)
    {
        extensions = [];
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            return TryParseExtensions(File.ReadAllText(path), out extensions);
        }
        catch
        {
            return false;
        }
    }

    public static bool TryParseExtensions(string content, out IReadOnlyList<string> extensions)
    {
        extensions = [];
        if (string.IsNullOrWhiteSpace(content))
        {
            return false;
        }

        var lines = content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index < lines.Length; index++)
        {
            if (!lines[index].Trim().Equals(ExtensionsHeader, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var values = new List<string>();
            for (var lineIndex = index + 1; lineIndex < lines.Length; lineIndex++)
            {
                var line = lines[lineIndex].Trim();
                if (line.Length == 0 || line.EndsWith(':'))
                {
                    break;
                }

                values.AddRange(ParseExtensionTokens(line));
            }

            extensions = NormalizeExtensionList(values);
            return extensions.Count > 0;
        }

        return false;
    }

    private static IEnumerable<string> ParseExtensionTokens(string line)
    {
        foreach (var token in line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var normalized = SkipHashExtensionsParser.NormalizeExtension(token);
            if (!string.IsNullOrEmpty(normalized))
            {
                yield return normalized;
            }
        }
    }

    private static IReadOnlyList<string> NormalizeExtensionList(IEnumerable<string> extensions)
    {
        var normalized = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var extension in extensions)
        {
            if (extension is "zip" or "7z" || !seen.Add(extension))
            {
                continue;
            }

            normalized.Add(extension);
        }

        return normalized.OrderBy(extension => extension, StringComparer.OrdinalIgnoreCase).ToList();
    }
}

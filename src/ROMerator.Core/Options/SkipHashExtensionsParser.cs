namespace ROMerator.Core.Options;

public static class SkipHashExtensionsParser
{
    public static HashSet<string> Parse(string? extensionsText)
    {
        var extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(extensionsText))
        {
            return extensions;
        }

        foreach (var segment in extensionsText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var normalized = NormalizeExtension(segment);
            if (!string.IsNullOrEmpty(normalized))
            {
                extensions.Add(normalized);
            }
        }

        return extensions;
    }

    public static string Format(IEnumerable<string> extensions) =>
        string.Join(", ", extensions.OrderBy(extension => extension, StringComparer.OrdinalIgnoreCase));

    public static string NormalizeList(string? extensionsText) =>
        Format(Parse(extensionsText));

    public static string NormalizeExtension(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return string.Empty;
        }

        var trimmed = extension.Trim();
        if (trimmed.StartsWith('.'))
        {
            trimmed = trimmed[1..];
        }

        return trimmed.ToLowerInvariant();
    }
}

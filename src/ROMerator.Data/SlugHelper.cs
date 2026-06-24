using System.Text;
using System.Text.RegularExpressions;

namespace ROMerator.Data;

public static partial class SlugHelper
{
    public static string FromName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        var normalized = name.Trim().ToLowerInvariant();
        var builder = new StringBuilder(normalized.Length);

        foreach (var character in normalized)
        {
            builder.Append(char.IsAsciiLetterOrDigit(character) ? character : '-');
        }

        var slug = CollapseHyphens().Replace(builder.ToString(), "-").Trim('-');
        return string.IsNullOrEmpty(slug) ? "platform" : slug;
    }

    [GeneratedRegex("-{2,}")]
    private static partial Regex CollapseHyphens();
}

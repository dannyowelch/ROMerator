using System.Text.RegularExpressions;

namespace ROMerator.Core.Collection;

public static class TitleSimilarity
{
    public const double TypoSimilarityThreshold = 0.92;

    private static readonly Regex BracketTagPattern = new(@"\[[^\]]*\]", RegexOptions.Compiled);
    private static readonly Regex ParentheticalTagPattern = new(@"\([^)]*\)", RegexOptions.Compiled);
    private static readonly Regex NonAlphanumericPattern = new(@"[^a-z0-9\s]+", RegexOptions.Compiled);
    private static readonly Regex WhitespacePattern = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex TrailingSequelPattern = new(
        @"\s+(?:part\s+)?(?<sequel>\d+|i{1,3}|iv|vi{0,3}|ix|x|xi{0,3}|xii|xiii|xiv|xv)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool AreSimilar(string titleA, string titleB) =>
        AreSimilarParsed(Parse(titleA), Parse(titleB));

    public static bool AreSimilarParsed(TitleParts partsA, TitleParts partsB)
    {
        if (partsA.Base.Length == 0 || partsB.Base.Length == 0)
        {
            return partsA.Base == partsB.Base && partsA.Sequel == partsB.Sequel;
        }

        if (!SequelsMatch(partsA.Sequel, partsB.Sequel))
        {
            return false;
        }

        if (partsA.Base == partsB.Base)
        {
            return true;
        }

        if (IsExtendedTitle(partsA.Base, partsB.Base) || IsExtendedTitle(partsB.Base, partsA.Base))
        {
            return false;
        }

        return ComputeTypoSimilarity(partsA.Base, partsB.Base) >= TypoSimilarityThreshold;
    }

    public static string Normalize(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return string.Empty;
        }

        var normalized = title.Trim().ToLowerInvariant();
        normalized = BracketTagPattern.Replace(normalized, " ");
        normalized = ParentheticalTagPattern.Replace(normalized, " ");
        normalized = normalized.Replace('_', ' ').Replace('.', ' ');
        normalized = NonAlphanumericPattern.Replace(normalized, " ");
        normalized = WhitespacePattern.Replace(normalized, " ").Trim();
        return normalized;
    }

    public static TitleParts Parse(string title)
    {
        var normalized = Normalize(title);
        if (normalized.Length == 0)
        {
            return new TitleParts(string.Empty, null);
        }

        var match = TrailingSequelPattern.Match(normalized);
        if (!match.Success)
        {
            return new TitleParts(normalized, null);
        }

        var sequel = NormalizeSequel(match.Groups["sequel"].Value);
        var baseTitle = normalized[..match.Index].TrimEnd();
        return new TitleParts(baseTitle, sequel);
    }

    private static bool SequelsMatch(string? left, string? right) =>
        string.Equals(left, right, StringComparison.Ordinal);

    private static bool IsExtendedTitle(string shorter, string longer)
    {
        if (shorter.Length >= longer.Length)
        {
            return false;
        }

        if (!longer.StartsWith(shorter, StringComparison.Ordinal))
        {
            return false;
        }

        return longer[shorter.Length] == ' ';
    }

    private static double ComputeTypoSimilarity(string left, string right)
    {
        var maxLength = Math.Max(left.Length, right.Length);
        if (maxLength < 4)
        {
            return left == right ? 1.0 : 0.0;
        }

        var minLength = Math.Min(left.Length, right.Length);
        if ((double)minLength / maxLength < 0.85)
        {
            return 0.0;
        }

        var distance = LevenshteinDistance(left, right);
        return 1.0 - (double)distance / maxLength;
    }

    private static string? NormalizeSequel(string raw)
    {
        raw = raw.Trim().ToLowerInvariant();
        if (int.TryParse(raw, out var number))
        {
            return number.ToString();
        }

        return raw switch
        {
            "i" => "1",
            "ii" => "2",
            "iii" => "3",
            "iv" => "4",
            "v" => "5",
            "vi" => "6",
            "vii" => "7",
            "viii" => "8",
            "ix" => "9",
            "x" => "10",
            "xi" => "11",
            "xii" => "12",
            "xiii" => "13",
            "xiv" => "14",
            "xv" => "15",
            _ => raw
        };
    }

    private static int LevenshteinDistance(string left, string right)
    {
        if (left.Length == 0)
        {
            return right.Length;
        }

        if (right.Length == 0)
        {
            return left.Length;
        }

        var previous = new int[right.Length + 1];
        var current = new int[right.Length + 1];

        for (var column = 0; column <= right.Length; column++)
        {
            previous[column] = column;
        }

        for (var row = 1; row <= left.Length; row++)
        {
            current[0] = row;

            for (var column = 1; column <= right.Length; column++)
            {
                var substitutionCost = left[row - 1] == right[column - 1] ? 0 : 1;
                current[column] = Math.Min(
                    Math.Min(current[column - 1] + 1, previous[column] + 1),
                    previous[column - 1] + substitutionCost);
            }

            (previous, current) = (current, previous);
        }

        return previous[right.Length];
    }
}

public readonly record struct TitleParts(string Base, string? Sequel);

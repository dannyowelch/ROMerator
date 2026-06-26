namespace ROMerator.Core.RomCollections;

public static class CollectionPathResolver
{
    public static string ResolveAbsolutePath(string collectionRootPath, string relativePath)
    {
        var normalizedRelative = relativePath.Replace('/', Path.DirectorySeparatorChar);
        return Path.GetFullPath(Path.Combine(collectionRootPath, normalizedRelative));
    }

    public static string ToRelativePath(string collectionRootPath, string absolutePath)
    {
        var relative = Path.GetRelativePath(collectionRootPath, absolutePath);
        return relative.Replace(Path.DirectorySeparatorChar, '/');
    }

    public static string NormalizeRootPath(string path)
    {
        var trimmed = path.Trim();
        try
        {
            return Path.GetFullPath(trimmed)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return trimmed;
        }
    }

    public static string NormalizeRelativePath(string relativePath) =>
        relativePath.Replace('\\', '/').TrimStart('/');

    public static string RebaseRelativePathPrefix(string relativePath, string oldPrefix, string newPrefix)
    {
        var normalized = NormalizeRelativePath(relativePath);
        var oldNormalized = NormalizeRelativePath(oldPrefix);
        var newNormalized = NormalizeRelativePath(newPrefix);

        if (normalized.Equals(oldNormalized, StringComparison.OrdinalIgnoreCase))
        {
            return newNormalized;
        }

        var oldWithSlash = oldNormalized + "/";
        if (normalized.StartsWith(oldWithSlash, StringComparison.OrdinalIgnoreCase))
        {
            return newNormalized + normalized[oldNormalized.Length..];
        }

        return normalized;
    }

    public static bool IsUnderRelativePathPrefix(string relativePath, string prefix)
    {
        var normalized = NormalizeRelativePath(relativePath);
        var prefixNormalized = NormalizeRelativePath(prefix);

        return normalized.Equals(prefixNormalized, StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith(prefixNormalized + "/", StringComparison.OrdinalIgnoreCase);
    }
}

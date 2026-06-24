namespace ROMerator.Core.Collection;

public static class DuplicateDetector
{
    public static void ApplyDuplicateFlags(IList<CollectionEntry> entries)
    {
        foreach (var entry in entries)
        {
            entry.DuplicateKind = DuplicateKind.None;
        }

        MarkHashDuplicates(entries);
        MarkNameAndSizeDuplicates(entries);
    }

    private static void MarkHashDuplicates(IList<CollectionEntry> entries)
    {
        var groups = entries
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Sha1))
            .GroupBy(entry => entry.Sha1!, StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups.Where(group => group.Count() > 1))
        {
            foreach (var entry in group)
            {
                entry.DuplicateKind = DuplicateKind.Hash;
            }
        }
    }

    private static void MarkNameAndSizeDuplicates(IList<CollectionEntry> entries)
    {
        var groups = entries
            .Where(entry => entry.DuplicateKind == DuplicateKind.None)
            .GroupBy(entry => CreateWeakKey(entry.Filename, entry.SizeBytes), StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups.Where(group => group.Count() > 1))
        {
            foreach (var entry in group)
            {
                entry.DuplicateKind = DuplicateKind.NameAndSize;
            }
        }
    }

    internal static string CreateWeakKey(string filename, long sizeBytes) =>
        $"{filename.Trim().ToLowerInvariant()}|{sizeBytes}";
}

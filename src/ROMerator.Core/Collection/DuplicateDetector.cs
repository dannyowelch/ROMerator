namespace ROMerator.Core.Collection;

public static class DuplicateDetector
{
    public static void ApplyDuplicateFlags(IList<PlatformLibraryEntry> entries)
    {
        foreach (var entry in entries)
        {
            entry.DuplicateKind = DuplicateKind.None;
        }

        MarkHashDuplicates(entries);
        MarkSimilarFilenameDuplicates(entries);
    }

    private static void MarkHashDuplicates(IList<PlatformLibraryEntry> entries)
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

    private static void MarkSimilarFilenameDuplicates(IList<PlatformLibraryEntry> entries)
    {
        if (entries.Count < 2)
        {
            return;
        }

        var parent = Enumerable.Range(0, entries.Count).ToArray();

        for (var i = 0; i < entries.Count; i++)
        {
            for (var j = i + 1; j < entries.Count; j++)
            {
                if (TitleSimilarity.AreSimilar(entries[i].GameTitle, entries[j].GameTitle))
                {
                    Union(parent, i, j);
                }
            }
        }

        var groups = entries
            .Select((entry, index) => (entry, index))
            .GroupBy(item => Find(parent, item.index));

        foreach (var group in groups.Where(group => group.Count() > 1))
        {
            foreach (var (entry, _) in group)
            {
                if (entry.DuplicateKind == DuplicateKind.None)
                {
                    entry.DuplicateKind = DuplicateKind.SimilarFilename;
                }
            }
        }
    }

    private static int Find(int[] parent, int index)
    {
        while (parent[index] != index)
        {
            parent[index] = parent[parent[index]];
            index = parent[index];
        }

        return index;
    }

    private static void Union(int[] parent, int left, int right)
    {
        var leftRoot = Find(parent, left);
        var rightRoot = Find(parent, right);

        if (leftRoot == rightRoot)
        {
            return;
        }

        parent[rightRoot] = leftRoot;
    }
}

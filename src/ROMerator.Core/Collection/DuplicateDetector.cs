namespace ROMerator.Core.Collection;

public static class DuplicateDetector
{
    public static void ApplyDuplicateFlags(IList<PlatformLibraryEntry> entries)
    {
        foreach (var entry in entries)
        {
            entry.DuplicateKind = DuplicateKind.None;
        }

        MarkContainerHashDuplicates(entries);
        MarkInnerHashDuplicates(entries);
        MarkSimilarFilenameDuplicates(entries);
    }

    private static void MarkContainerHashDuplicates(IList<PlatformLibraryEntry> entries)
    {
        var groups = entries
            .Where(entry => !string.IsNullOrWhiteSpace(entry.ContainerSha1))
            .GroupBy(entry => entry.ContainerSha1!, StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups.Where(group => group.Count() > 1))
        {
            foreach (var entry in group)
            {
                entry.DuplicateKind = DuplicateKind.ContainerHash;
            }
        }
    }

    private static void MarkInnerHashDuplicates(IList<PlatformLibraryEntry> entries)
    {
        var groups = entries
            .Where(entry => !string.IsNullOrWhiteSpace(entry.PrimaryInnerSha1))
            .GroupBy(entry => entry.PrimaryInnerSha1!, StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups.Where(group => group.Count() > 1))
        {
            foreach (var entry in group)
            {
                if (entry.DuplicateKind == DuplicateKind.None)
                {
                    entry.DuplicateKind = DuplicateKind.InnerHash;
                }
            }
        }
    }

    private static void MarkSimilarFilenameDuplicates(IList<PlatformLibraryEntry> entries)
    {
        if (entries.Count < 2)
        {
            return;
        }

        var parsedTitles = entries
            .Select(entry => TitleSimilarity.Parse(entry.GameTitle))
            .ToArray();
        var parent = Enumerable.Range(0, entries.Count).ToArray();

        LinkExactTitleMatches(parsedTitles, parent);
        LinkTypoTitleMatches(parsedTitles, parent);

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

    private static void LinkExactTitleMatches(TitleParts[] parsedTitles, int[] parent)
    {
        var exactGroups = new Dictionary<(string Base, string Sequel), List<int>>();

        for (var index = 0; index < parsedTitles.Length; index++)
        {
            var parts = parsedTitles[index];
            var key = (parts.Base, parts.Sequel ?? string.Empty);
            if (!exactGroups.TryGetValue(key, out var group))
            {
                group = [];
                exactGroups[key] = group;
            }

            group.Add(index);
        }

        foreach (var group in exactGroups.Values.Where(group => group.Count > 1))
        {
            var anchor = group[0];
            for (var index = 1; index < group.Count; index++)
            {
                Union(parent, anchor, group[index]);
            }
        }
    }

    private static void LinkTypoTitleMatches(TitleParts[] parsedTitles, int[] parent)
    {
        var blocks = new Dictionary<(string Sequel, char FirstChar), List<int>>();

        for (var index = 0; index < parsedTitles.Length; index++)
        {
            var baseTitle = parsedTitles[index].Base;
            if (baseTitle.Length == 0)
            {
                continue;
            }

            var blockKey = (parsedTitles[index].Sequel ?? string.Empty, baseTitle[0]);
            if (!blocks.TryGetValue(blockKey, out var block))
            {
                block = [];
                blocks[blockKey] = block;
            }

            block.Add(index);
        }

        foreach (var block in blocks.Values)
        {
            for (var left = 0; left < block.Count; left++)
            {
                for (var right = left + 1; right < block.Count; right++)
                {
                    var leftIndex = block[left];
                    var rightIndex = block[right];
                    var leftParts = parsedTitles[leftIndex];
                    var rightParts = parsedTitles[rightIndex];

                    if (leftParts.Base == rightParts.Base)
                    {
                        continue;
                    }

                    if (!CouldBeTypoMatch(leftParts.Base, rightParts.Base))
                    {
                        continue;
                    }

                    if (TitleSimilarity.AreSimilarParsed(leftParts, rightParts))
                    {
                        Union(parent, leftIndex, rightIndex);
                    }
                }
            }
        }
    }

    private static bool CouldBeTypoMatch(string left, string right)
    {
        var maxLength = Math.Max(left.Length, right.Length);
        if (maxLength < 4)
        {
            return true;
        }

        var minLength = Math.Min(left.Length, right.Length);
        return (double)minLength / maxLength >= 0.85;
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

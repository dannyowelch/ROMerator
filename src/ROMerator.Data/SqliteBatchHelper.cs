namespace ROMerator.Data;

internal static class SqliteBatchHelper
{
    /// <summary>
    /// SQLite limits the number of bound variables per statement (commonly 999).
    /// Keep IN-clause batches below that limit.
    /// </summary>
    public const int MaxInClauseParameters = 500;

    public static IEnumerable<IReadOnlyList<T>> Chunk<T>(IReadOnlyList<T> items, int chunkSize = MaxInClauseParameters)
    {
        if (items.Count == 0)
        {
            return [];
        }

        var chunks = new List<IReadOnlyList<T>>();
        for (var index = 0; index < items.Count; index += chunkSize)
        {
            var count = Math.Min(chunkSize, items.Count - index);
            var chunk = new List<T>(count);
            for (var offset = 0; offset < count; offset++)
            {
                chunk.Add(items[index + offset]);
            }

            chunks.Add(chunk);
        }

        return chunks;
    }
}

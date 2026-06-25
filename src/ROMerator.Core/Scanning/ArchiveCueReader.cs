using SharpCompress.Archives;

namespace ROMerator.Core.Scanning;

public static class ArchiveCueReader
{
    public static async Task<string?> TryReadCueContentAsync(
        string archivePath,
        string cueInnerPath,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(archivePath))
        {
            return null;
        }

        var normalizedTarget = cueInnerPath.Replace('\\', '/');

        using var archive = ArchiveFactory.OpenArchive(archivePath);
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (entry.IsDirectory || string.IsNullOrEmpty(entry.Key))
            {
                continue;
            }

            var entryPath = entry.Key.Replace('\\', '/');
            if (!entryPath.Equals(normalizedTarget, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            await using var stream = entry.OpenEntryStream();
            using var reader = new StreamReader(stream);
            return await reader.ReadToEndAsync(cancellationToken);
        }

        return null;
    }
}

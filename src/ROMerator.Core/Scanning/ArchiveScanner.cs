using ROMerator.Core.Hashing;
using SharpCompress.Archives;

namespace ROMerator.Core.Scanning;

public sealed record ArchiveEntryScanResult(
    string InnerPath,
    long Size,
    string? Sha1);

public static class ArchiveScanner
{
    public static async Task<IReadOnlyList<ArchiveEntryScanResult>> ScanArchiveAsync(
        string archivePath,
        CancellationToken cancellationToken,
        Func<long, string, bool>? shouldHash = null,
        RomExtensionFilter? extensionFilter = null)
    {
        var results = new List<ArchiveEntryScanResult>();
        shouldHash ??= static (_, _) => true;
        extensionFilter ??= RomExtensionFilter.Default;

        using var archive = ArchiveFactory.OpenArchive(archivePath);
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (entry.IsDirectory)
            {
                continue;
            }

            var key = entry.Key;
            if (string.IsNullOrEmpty(key))
            {
                continue;
            }

            var innerPath = key.Replace('\\', '/');
            if (!extensionFilter.ShouldScanArchiveEntry(innerPath))
            {
                continue;
            }

            var size = entry.Size;
            string? sha1 = null;

            if (shouldHash(size, innerPath))
            {
                try
                {
                    await using var stream = entry.OpenEntryStream();
                    sha1 = await FileHasher.ComputeSha1HexAsync(stream, cancellationToken);
                }
                catch
                {
                    // Keep metadata even if hashing fails.
                }
            }

            results.Add(new ArchiveEntryScanResult(innerPath, size, sha1));
        }

        return results;
    }
}

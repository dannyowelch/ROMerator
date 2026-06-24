using System.Security.Cryptography;

namespace ROMerator.Core.Hashing;

public static class FileHasher
{
    public static async Task<string> ComputeSha1HexAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 1024 * 1024,
            useAsync: true);

        return await ComputeSha1HexAsync(stream, cancellationToken);
    }

    public static async Task<string> ComputeSha1HexAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        var hashBytes = await SHA1.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }
}

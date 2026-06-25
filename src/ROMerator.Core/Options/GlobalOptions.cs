namespace ROMerator.Core.Options;

public sealed class GlobalOptions
{
    public const long DefaultLargeFileHashThresholdBytes = 5L * 1024 * 1024 * 1024;

    public const string DefaultSkipHashExtensions = "chd, iso, bin, rvz, wua, pbp";

    /// <summary>
    /// When true (default), SHA-1 hashing is skipped for files larger than <see cref="LargeFileHashThresholdBytes"/>.
    /// When false, all files are hashed during scans.
    /// </summary>
    public bool SkipHashForLargeFiles { get; set; } = true;

    public long LargeFileHashThresholdBytes { get; set; } = DefaultLargeFileHashThresholdBytes;

    /// <summary>
    /// When true (default), SHA-1 hashing is skipped for files whose extension appears in <see cref="SkipHashExtensions"/>.
    /// </summary>
    public bool SkipHashForExtensions { get; set; } = true;

    public string SkipHashExtensions { get; set; } = DefaultSkipHashExtensions;

    public bool ShouldHash(long sizeBytes, string? extension, HashSet<string>? skipExtensions = null)
    {
        if (SkipHashForExtensions)
        {
            var normalized = SkipHashExtensionsParser.NormalizeExtension(extension);
            if (!string.IsNullOrEmpty(normalized))
            {
                var extensions = skipExtensions ?? SkipHashExtensionsParser.Parse(SkipHashExtensions);
                if (extensions.Contains(normalized))
                {
                    return false;
                }
            }
        }

        return !SkipHashForLargeFiles || sizeBytes <= LargeFileHashThresholdBytes;
    }

    public GlobalOptions Clone() => new()
    {
        SkipHashForLargeFiles = SkipHashForLargeFiles,
        LargeFileHashThresholdBytes = LargeFileHashThresholdBytes,
        SkipHashForExtensions = SkipHashForExtensions,
        SkipHashExtensions = SkipHashExtensions
    };
}

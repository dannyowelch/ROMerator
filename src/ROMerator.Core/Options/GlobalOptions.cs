namespace ROMerator.Core.Options;

public sealed class GlobalOptions
{
    public const long DefaultLargeFileHashThresholdBytes = 5L * 1024 * 1024 * 1024;

    public const string DefaultSkipHashExtensions = "chd, iso, bin, rvz, wua, pbp";

    /// <summary>
    /// When zero, scan parallelism defaults to half of <see cref="Environment.ProcessorCount"/>.
    /// </summary>
    public const int DefaultScanParallelism = 0;

    public const int MaxScanParallelism = 64;

    /// <summary>
    /// When true (default), SHA-1 hashing is skipped for files larger than <see cref="LargeFileHashThresholdBytes"/>.
    /// When false, all files are hashed during scans.
    /// </summary>
    public bool SkipHashForLargeFiles { get; set; } = true;

    public long LargeFileHashThresholdBytes { get; set; } = DefaultLargeFileHashThresholdBytes;

    /// <summary>
    /// When true (default), SHA-1 hashing is skipped for loose files whose extension appears in
    /// <see cref="SkipHashExtensions"/>. Inner ROM entries in archives are not affected.
    /// </summary>
    public bool SkipHashForExtensions { get; set; } = true;

    public string SkipHashExtensions { get; set; } = DefaultSkipHashExtensions;

    /// <summary>
    /// When true (default), SHA-1 hashing is skipped for archive container files (.zip, .7z).
    /// Inner ROM entries are still hashed according to other hashing rules.
    /// </summary>
    public bool SkipHashForArchiveContainers { get; set; } = true;

    /// <summary>
    /// Number of files to hash and process concurrently during scans.
    /// Zero uses half of <see cref="Environment.ProcessorCount"/> (logical processors).
    /// </summary>
    public int ScanParallelism { get; set; } = DefaultScanParallelism;

    /// <summary>
    /// When true, scan extension lists may be sourced from systeminfo.txt files in mapped ROM folders.
    /// When false (default), platform catalog defaults and saved platform settings are used instead.
    /// </summary>
    public bool UseSystemInfoScanExtensions { get; set; }

    public static int ResolveAutomaticScanParallelism() =>
        Math.Max(1, Environment.ProcessorCount / 2);

    public int ResolveScanParallelism()
    {
        if (ScanParallelism <= 0)
        {
            return ResolveAutomaticScanParallelism();
        }

        return Math.Min(ScanParallelism, MaxScanParallelism);
    }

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

    public bool ShouldHashArchiveInnerEntry(long sizeBytes) =>
        !SkipHashForLargeFiles || sizeBytes <= LargeFileHashThresholdBytes;

    public GlobalOptions Clone() => new()
    {
        SkipHashForLargeFiles = SkipHashForLargeFiles,
        LargeFileHashThresholdBytes = LargeFileHashThresholdBytes,
        SkipHashForExtensions = SkipHashForExtensions,
        SkipHashExtensions = SkipHashExtensions,
        SkipHashForArchiveContainers = SkipHashForArchiveContainers,
        ScanParallelism = ScanParallelism,
        UseSystemInfoScanExtensions = UseSystemInfoScanExtensions
    };
}

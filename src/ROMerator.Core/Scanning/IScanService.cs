namespace ROMerator.Core.Scanning;

public interface IScanService
{
    Task<ScanResult> ScanPlatformAsync(
        long platformId,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default);
}

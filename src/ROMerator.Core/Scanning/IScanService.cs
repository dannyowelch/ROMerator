namespace ROMerator.Core.Scanning;

public interface IScanService
{
    Task<ScanResult> ScanCollectionAsync(
        long collectionId,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<ScanResult> ScanPlatformAsync(
        long platformId,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default);

    Task<ScanResult> ScanAllCollectionsAsync(
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default);
}

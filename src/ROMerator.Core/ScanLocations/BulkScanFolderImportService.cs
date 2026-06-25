using ROMerator.Core.Platforms;
using ROMerator.Data.Entities;

namespace ROMerator.Core.ScanLocations;

public sealed class BulkScanFolderImportService
{
    private readonly PlatformService _platformService;
    private readonly ScanLocationService _scanLocationService;

    public BulkScanFolderImportService(
        PlatformService platformService,
        ScanLocationService scanLocationService)
    {
        _platformService = platformService;
        _scanLocationService = scanLocationService;
    }

    public IReadOnlyList<ScanFolderImportPreviewItem> BuildPreview(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            throw new ArgumentException("Root folder path is required.", nameof(rootPath));
        }

        var normalizedRoot = NormalizeRootPath(rootPath);
        if (!Directory.Exists(normalizedRoot))
        {
            throw new DirectoryNotFoundException($"Folder not found: {normalizedRoot}");
        }

        var platforms = _platformService.GetAllPlatforms();
        var previewItems = new List<ScanFolderImportPreviewItem>();

        foreach (var folderPath in DiscoverSubfolders(normalizedRoot))
        {
            var folderName = Path.GetFileName(folderPath);
            var match = PlatformFolderMatcher.Match(folderName, platforms);
            var isPlaceholder = ScanFolderPlaceholderDetector.IsPlaceholderFolder(folderPath);

            previewItems.Add(new ScanFolderImportPreviewItem
            {
                FolderName = folderName,
                FolderPath = folderPath,
                SuggestedPlatformId = match?.Platform.Id,
                SuggestedPlatformName = match?.Platform.Name,
                MatchReason = match?.Reason,
                IsPlaceholderFolder = isPlaceholder,
                PlaceholderReason = isPlaceholder
                    ? ScanFolderPlaceholderDetector.DescribePlaceholder(folderPath)
                    : null
            });
        }

        return previewItems;
    }

    public BulkScanFolderImportResult Apply(
        IReadOnlyList<ScanFolderImportRequestItem> items,
        string? locationDescription = null)
    {
        var addedCount = 0;
        var skippedDuplicateCount = 0;
        var skippedCount = 0;
        var errors = new List<string>();

        foreach (var item in items)
        {
            if (!item.PlatformId.HasValue)
            {
                skippedCount++;
                continue;
            }

            try
            {
                _scanLocationService.AddScanLocation(
                    item.PlatformId.Value,
                    item.FolderPath,
                    locationDescription);
                addedCount++;
            }
            catch (InvalidOperationException ex)
            {
                skippedDuplicateCount++;
                errors.Add($"{item.FolderPath}: {ex.Message}");
            }
            catch (Exception ex)
            {
                errors.Add($"{item.FolderPath}: {ex.Message}");
            }
        }

        return new BulkScanFolderImportResult(
            addedCount,
            skippedDuplicateCount,
            skippedCount,
            errors);
    }

    public static IReadOnlyList<string> DiscoverSubfolders(string rootPath) =>
        Directory.EnumerateDirectories(rootPath)
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .Select(NormalizeRootPath)
            .ToList();

    private static string NormalizeRootPath(string path)
    {
        var trimmed = path.Trim();
        try
        {
            return Path.GetFullPath(trimmed);
        }
        catch
        {
            return trimmed;
        }
    }
}

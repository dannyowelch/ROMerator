using ROMerator.Core.Platforms;
using ROMerator.Core.ScanLocations;

namespace ROMerator.Core.RomCollections;

public sealed class RomCollectionImportService
{
    private readonly PlatformService _platformService;
    private readonly RomCollectionService _collectionService;

    public RomCollectionImportService(
        PlatformService platformService,
        RomCollectionService collectionService)
    {
        _platformService = platformService;
        _collectionService = collectionService;
    }

    public IReadOnlyList<ScanFolderImportPreviewItem> BuildPreview(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            throw new ArgumentException("Root folder path is required.", nameof(rootPath));
        }

        var normalizedRoot = CollectionPathResolver.NormalizeRootPath(rootPath);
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

    public IReadOnlyList<ScanFolderImportPreviewItem> BuildUnmappedFolderPreview(
        string rootPath,
        IReadOnlyCollection<string> mappedRelativeFolderPaths)
    {
        if (mappedRelativeFolderPaths.Count == 0)
        {
            return BuildPreview(rootPath);
        }

        var mappedFolders = new HashSet<string>(mappedRelativeFolderPaths, StringComparer.OrdinalIgnoreCase);
        return BuildPreview(rootPath)
            .Where(item => !mappedFolders.Contains(CollectionPathResolver.NormalizeRelativePath(item.FolderName)))
            .ToList();
    }

    public RomCollectionImportResult Apply(
        string collectionName,
        string rootPath,
        IReadOnlyList<ScanFolderImportRequestItem> items,
        string? description = null)
    {
        var normalizedRoot = CollectionPathResolver.NormalizeRootPath(rootPath);
        var collection = _collectionService.CreateCollection(collectionName, normalizedRoot, description);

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
                var relativeFolder = CollectionPathResolver.NormalizeRelativePath(
                    Path.GetFileName(item.FolderPath));
                _collectionService.AddPlatformFolder(collection.Id, item.PlatformId.Value, relativeFolder);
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

        return new RomCollectionImportResult(collection.Id, addedCount, skippedDuplicateCount, skippedCount, errors);
    }

    public static IReadOnlyList<string> DiscoverSubfolders(string rootPath) =>
        Directory.EnumerateDirectories(rootPath)
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .Select(path => CollectionPathResolver.NormalizeRootPath(path))
            .ToList();
}

public sealed record RomCollectionImportResult(
    long CollectionId,
    int AddedCount,
    int SkippedDuplicateCount,
    int SkippedCount,
    IReadOnlyList<string> Errors);

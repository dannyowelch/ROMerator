using ROMerator.Core.Platforms;
using ROMerator.Data.Entities;

namespace ROMerator.Core.RomCollections;

public sealed class CollectionFolderSyncService
{
    private readonly RomCollectionService _collectionService;
    private readonly PlatformService _platformService;

    public CollectionFolderSyncService(
        RomCollectionService collectionService,
        PlatformService platformService)
    {
        _collectionService = collectionService;
        _platformService = platformService;
    }

    public CollectionFolderSyncPreview BuildPreview(long collectionId, string rootPath)
    {
        if (_collectionService.GetCollection(collectionId) is null)
        {
            throw new InvalidOperationException($"Collection {collectionId} was not found.");
        }

        var normalizedRoot = CollectionPathResolver.NormalizeRootPath(rootPath);
        if (!Directory.Exists(normalizedRoot))
        {
            throw new DirectoryNotFoundException($"Folder not found: {normalizedRoot}");
        }

        var mappedFolders = _collectionService.GetPlatformFolders(collectionId);
        var diskFolderPaths = RomCollectionImportService.DiscoverSubfolders(normalizedRoot);
        var diskFolderNames = diskFolderPaths
            .Select(path => CollectionPathResolver.NormalizeRelativePath(Path.GetFileName(path)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var mappedPaths = mappedFolders
            .Select(folder => folder.RelativeFolderPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var unchangedCount = 0;
        var missingMappings = new List<CollectionPlatformFolder>();
        foreach (var mapping in mappedFolders)
        {
            if (diskFolderNames.Contains(mapping.RelativeFolderPath))
            {
                unchangedCount++;
            }
            else
            {
                missingMappings.Add(mapping);
            }
        }

        var missingItems = missingMappings
            .Select(mapping => ToMissingItem(mapping))
            .OrderBy(item => item.RelativeFolderPath, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var knownUnmapped = _collectionService.GetUnmappedFolders(collectionId)
            .Select(folder => folder.RelativeFolderPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var newItems = diskFolderNames
            .Where(name => !mappedPaths.Contains(name))
            .Where(name => !knownUnmapped.Contains(name))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Select(name => new CollectionFolderSyncNewFolderItem(
                name,
                CollectionPathResolver.ResolveAbsolutePath(normalizedRoot, name)))
            .ToList();

        return new CollectionFolderSyncPreview(unchangedCount, missingItems, newItems);
    }

    public CollectionFolderSyncResult Commit(
        long collectionId,
        string rootPath,
        CollectionFolderSyncPreview preview,
        IReadOnlyList<CollectionFolderSyncPairing> pairings)
    {
        if (_collectionService.GetCollection(collectionId) is null)
        {
            throw new InvalidOperationException($"Collection {collectionId} was not found.");
        }

        ValidatePairings(preview, pairings);

        var renames = new List<CollectionFolderRename>();
        var pairedMappingIds = new HashSet<long>();
        var pairedNewFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var pairing in pairings)
        {
            var missing = preview.MissingMappings.First(item => item.MappingId == pairing.MissingMappingId);
            _collectionService.RenamePlatformFolderRelativePath(pairing.MissingMappingId, pairing.NewFolderName);
            _collectionService.RemoveUnmappedFolder(collectionId, pairing.NewFolderName);
            renames.Add(new CollectionFolderRename(
                missing.RelativeFolderPath,
                CollectionPathResolver.NormalizeRelativePath(pairing.NewFolderName),
                missing.PlatformId));
            pairedMappingIds.Add(pairing.MissingMappingId);
            pairedNewFolders.Add(pairing.NewFolderName);
        }

        var removedFolderPaths = new List<string>();
        foreach (var missing in preview.MissingMappings)
        {
            if (pairedMappingIds.Contains(missing.MappingId))
            {
                continue;
            }

            removedFolderPaths.Add(missing.RelativeFolderPath);
            _collectionService.DeletePlatformFolder(missing.MappingId);
        }

        var addedFolderPaths = preview.NewFolders
            .Select(item => item.FolderName)
            .Where(name => !pairedNewFolders.Contains(name))
            .ToList();

        foreach (var folderPath in addedFolderPaths)
        {
            _collectionService.AddUnmappedFolder(collectionId, folderPath);
        }

        _collectionService.PurgeMissingUnmappedFolders(collectionId, rootPath);

        return new CollectionFolderSyncResult(
            preview.UnchangedCount,
            renames.Count,
            removedFolderPaths.Count,
            addedFolderPaths.Count,
            renames,
            removedFolderPaths,
            addedFolderPaths);
    }

    private CollectionFolderSyncMissingItem ToMissingItem(CollectionPlatformFolder mapping)
    {
        var platform = _platformService.GetPlatform(mapping.PlatformId);
        return new CollectionFolderSyncMissingItem(
            mapping.Id,
            mapping.RelativeFolderPath,
            mapping.PlatformId,
            platform?.Name ?? $"Platform {mapping.PlatformId}");
    }

    private static void ValidatePairings(
        CollectionFolderSyncPreview preview,
        IReadOnlyList<CollectionFolderSyncPairing> pairings)
    {
        var missingIds = preview.MissingMappings
            .Select(item => item.MappingId)
            .ToHashSet();
        var newFolderNames = preview.NewFolders
            .Select(item => item.FolderName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var usedMappingIds = new HashSet<long>();
        var usedNewFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var pairing in pairings)
        {
            if (!missingIds.Contains(pairing.MissingMappingId))
            {
                throw new InvalidOperationException("A folder pairing references a mapping that is not missing.");
            }

            if (!usedMappingIds.Add(pairing.MissingMappingId))
            {
                throw new InvalidOperationException("Each missing folder can only be paired once.");
            }

            var normalizedNewFolder = CollectionPathResolver.NormalizeRelativePath(pairing.NewFolderName);
            if (!newFolderNames.Contains(normalizedNewFolder))
            {
                throw new InvalidOperationException($"New folder '{pairing.NewFolderName}' was not found on disk.");
            }

            if (!usedNewFolders.Add(normalizedNewFolder))
            {
                throw new InvalidOperationException($"New folder '{pairing.NewFolderName}' is paired more than once.");
            }
        }
    }
}

using ROMerator.Data.Entities;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.RomCollections;

public sealed class RomCollectionService
{
    private readonly IRomCollectionRepository _collectionRepository;
    private readonly ICollectionPlatformFolderRepository _folderRepository;
    private readonly ICollectionUnmappedFolderRepository _unmappedFolderRepository;
    private readonly IGameFileRepository _gameFileRepository;
    private readonly IRomSetRepository _romSetRepository;

    public RomCollectionService(
        IRomCollectionRepository collectionRepository,
        ICollectionPlatformFolderRepository folderRepository,
        ICollectionUnmappedFolderRepository unmappedFolderRepository,
        IGameFileRepository gameFileRepository,
        IRomSetRepository romSetRepository)
    {
        _collectionRepository = collectionRepository;
        _folderRepository = folderRepository;
        _unmappedFolderRepository = unmappedFolderRepository;
        _gameFileRepository = gameFileRepository;
        _romSetRepository = romSetRepository;
    }

    public IReadOnlyList<RomCollection> GetAllCollections() =>
        _collectionRepository.GetAll();

    public RomCollection? GetCollection(long id) =>
        _collectionRepository.GetById(id);

    public IReadOnlyList<CollectionPlatformFolder> GetPlatformFolders(long collectionId) =>
        _folderRepository.GetByCollectionId(collectionId);

    public IReadOnlyList<CollectionUnmappedFolder> GetUnmappedFolders(long collectionId) =>
        _unmappedFolderRepository.GetByCollectionId(collectionId);

    public IReadOnlyList<CollectionPlatformFolder> GetFoldersForPlatform(long platformId) =>
        _folderRepository.GetByPlatformId(platformId);

    public IReadOnlyList<CollectionPlatformFolder> GetEnabledFoldersForPlatform(long platformId) =>
        _folderRepository.GetEnabledByPlatformId(platformId);

    public RomCollection CreateCollection(string name, string rootPath, string? description = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Collection name is required.", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(rootPath))
        {
            throw new ArgumentException("Collection root path is required.", nameof(rootPath));
        }

        var collection = new RomCollection
        {
            Name = name.Trim(),
            RootPath = CollectionPathResolver.NormalizeRootPath(rootPath),
            Description = description?.Trim() ?? string.Empty,
            Enabled = true
        };

        collection.Id = _collectionRepository.Insert(collection);
        return collection;
    }

    public RomCollection UpdateCollection(long id, string name, string rootPath, string description, bool enabled)
    {
        var existing = _collectionRepository.GetById(id)
            ?? throw new InvalidOperationException($"Collection {id} was not found.");

        existing.Name = name.Trim();
        existing.RootPath = CollectionPathResolver.NormalizeRootPath(rootPath);
        existing.Description = description.Trim();
        existing.Enabled = enabled;

        _collectionRepository.Update(existing);
        return existing;
    }

    public void UpdateRootPath(long id, string rootPath)
    {
        var existing = _collectionRepository.GetById(id)
            ?? throw new InvalidOperationException($"Collection {id} was not found.");

        existing.RootPath = CollectionPathResolver.NormalizeRootPath(rootPath);
        _collectionRepository.Update(existing);
    }

    public void DeleteCollection(long id)
    {
        if (_collectionRepository.GetById(id) is null)
        {
            throw new InvalidOperationException($"Collection {id} was not found.");
        }

        _collectionRepository.Delete(id);
    }

    public CollectionPlatformFolder AddPlatformFolder(
        long collectionId,
        long platformId,
        string relativeFolderPath)
    {
        if (string.IsNullOrWhiteSpace(relativeFolderPath))
        {
            throw new ArgumentException("Platform folder path is required.", nameof(relativeFolderPath));
        }

        var normalizedFolder = CollectionPathResolver.NormalizeRelativePath(relativeFolderPath);
        if (_folderRepository.FolderExistsForCollection(collectionId, normalizedFolder))
        {
            throw new InvalidOperationException("This platform folder is already configured for the collection.");
        }

        var nextPriority = _folderRepository.GetByCollectionId(collectionId).Count;
        var folder = new CollectionPlatformFolder
        {
            CollectionId = collectionId,
            PlatformId = platformId,
            RelativeFolderPath = normalizedFolder,
            Priority = nextPriority,
            Enabled = true,
            TierHint = ScanLocationTierHint.Neutral
        };

        folder.Id = _folderRepository.Insert(folder);
        _unmappedFolderRepository.DeleteByCollectionAndPath(collectionId, normalizedFolder);
        return folder;
    }

    public CollectionPlatformFolder UpdatePlatformFolder(
        long id,
        int priority,
        bool enabled,
        ScanLocationTierHint tierHint)
    {
        var existing = _folderRepository.GetById(id)
            ?? throw new InvalidOperationException($"Collection platform folder {id} was not found.");

        existing.Priority = priority;
        existing.Enabled = enabled;
        existing.TierHint = tierHint;
        _folderRepository.Update(existing);
        return existing;
    }

    public CollectionPlatformFolder ReassignPlatformFolder(long id, long newPlatformId)
    {
        if (newPlatformId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(newPlatformId), "A valid platform is required.");
        }

        var existing = _folderRepository.GetById(id)
            ?? throw new InvalidOperationException($"Collection platform folder {id} was not found.");

        if (existing.PlatformId == newPlatformId)
        {
            return existing;
        }

        existing.PlatformId = newPlatformId;
        _folderRepository.Update(existing);
        _gameFileRepository.ReassignPlatformForFolder(id, newPlatformId);
        _romSetRepository.ReassignPlatformForFolder(id, newPlatformId);
        return existing;
    }

    public void DeletePlatformFolder(long id)
    {
        if (_folderRepository.GetById(id) is null)
        {
            throw new InvalidOperationException($"Collection platform folder {id} was not found.");
        }

        _folderRepository.Delete(id);
    }

    public CollectionPlatformFolder RenamePlatformFolderRelativePath(long id, string newRelativeFolderPath)
    {
        if (string.IsNullOrWhiteSpace(newRelativeFolderPath))
        {
            throw new ArgumentException("Platform folder path is required.", nameof(newRelativeFolderPath));
        }

        var existing = _folderRepository.GetById(id)
            ?? throw new InvalidOperationException($"Collection platform folder {id} was not found.");

        var oldRelativePath = existing.RelativeFolderPath;
        var normalizedFolder = CollectionPathResolver.NormalizeRelativePath(newRelativeFolderPath);
        if (string.Equals(oldRelativePath, normalizedFolder, StringComparison.OrdinalIgnoreCase))
        {
            return existing;
        }

        if (_folderRepository.FolderExistsForCollection(existing.CollectionId, normalizedFolder, excludeId: id))
        {
            throw new InvalidOperationException("This platform folder is already configured for the collection.");
        }

        existing.RelativeFolderPath = normalizedFolder;
        _folderRepository.Update(existing);

        _gameFileRepository.RebaseRelativePaths(
            existing.CollectionId,
            existing.Id,
            oldRelativePath,
            normalizedFolder);
        _romSetRepository.RebaseFolderPaths(existing.CollectionId, oldRelativePath, normalizedFolder);

        return existing;
    }

    public CollectionUnmappedFolder AddUnmappedFolder(long collectionId, string relativeFolderPath)
    {
        if (string.IsNullOrWhiteSpace(relativeFolderPath))
        {
            throw new ArgumentException("Folder path is required.", nameof(relativeFolderPath));
        }

        var normalizedFolder = CollectionPathResolver.NormalizeRelativePath(relativeFolderPath);
        if (_folderRepository.FolderExistsForCollection(collectionId, normalizedFolder))
        {
            throw new InvalidOperationException("This folder is already mapped to a platform.");
        }

        if (_unmappedFolderRepository.FolderExistsForCollection(collectionId, normalizedFolder))
        {
            return _unmappedFolderRepository.GetByCollectionId(collectionId)
                .First(folder => string.Equals(
                    folder.RelativeFolderPath,
                    normalizedFolder,
                    StringComparison.OrdinalIgnoreCase));
        }

        var folder = new CollectionUnmappedFolder
        {
            CollectionId = collectionId,
            RelativeFolderPath = normalizedFolder
        };

        folder.Id = _unmappedFolderRepository.Insert(folder);
        return folder;
    }

    public void RemoveUnmappedFolder(long collectionId, string relativeFolderPath)
    {
        var normalizedFolder = CollectionPathResolver.NormalizeRelativePath(relativeFolderPath);
        _unmappedFolderRepository.DeleteByCollectionAndPath(collectionId, normalizedFolder);
    }

    public void ReconcileUnmappedFoldersFromDisk(long collectionId, string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
        {
            return;
        }

        var normalizedRoot = CollectionPathResolver.NormalizeRootPath(rootPath);
        var mappedPaths = _folderRepository.GetByCollectionId(collectionId)
            .Select(folder => folder.RelativeFolderPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var knownUnmappedPaths = _unmappedFolderRepository.GetByCollectionId(collectionId)
            .Select(folder => folder.RelativeFolderPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var folderPath in RomCollectionImportService.DiscoverSubfolders(normalizedRoot))
        {
            var relativeFolder = CollectionPathResolver.NormalizeRelativePath(Path.GetFileName(folderPath));
            if (mappedPaths.Contains(relativeFolder) || knownUnmappedPaths.Contains(relativeFolder))
            {
                continue;
            }

            AddUnmappedFolder(collectionId, relativeFolder);
        }
    }

    public void PurgeMissingUnmappedFolders(long collectionId, string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
        {
            return;
        }

        var normalizedRoot = CollectionPathResolver.NormalizeRootPath(rootPath);
        var diskFolderNames = RomCollectionImportService.DiscoverSubfolders(normalizedRoot)
            .Select(path => CollectionPathResolver.NormalizeRelativePath(Path.GetFileName(path)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var folder in _unmappedFolderRepository.GetByCollectionId(collectionId))
        {
            if (!diskFolderNames.Contains(folder.RelativeFolderPath))
            {
                _unmappedFolderRepository.Delete(folder.Id);
            }
        }
    }

    public void TouchLastScanned(long collectionId) =>
        _collectionRepository.TouchLastScanned(collectionId);

    public string ResolvePlatformFolderAbsolutePath(RomCollection collection, CollectionPlatformFolder folder) =>
        CollectionPathResolver.ResolveAbsolutePath(
            collection.RootPath,
            folder.RelativeFolderPath);
}

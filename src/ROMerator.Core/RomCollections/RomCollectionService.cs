using ROMerator.Data.Entities;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.RomCollections;

public sealed class RomCollectionService
{
    private readonly IRomCollectionRepository _collectionRepository;
    private readonly ICollectionPlatformFolderRepository _folderRepository;

    public RomCollectionService(
        IRomCollectionRepository collectionRepository,
        ICollectionPlatformFolderRepository folderRepository)
    {
        _collectionRepository = collectionRepository;
        _folderRepository = folderRepository;
    }

    public IReadOnlyList<RomCollection> GetAllCollections() =>
        _collectionRepository.GetAll();

    public RomCollection? GetCollection(long id) =>
        _collectionRepository.GetById(id);

    public IReadOnlyList<CollectionPlatformFolder> GetPlatformFolders(long collectionId) =>
        _folderRepository.GetByCollectionId(collectionId);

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

        if (_folderRepository.PlatformExistsForCollection(collectionId, platformId))
        {
            throw new InvalidOperationException("This platform is already mapped in the collection.");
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

    public void DeletePlatformFolder(long id)
    {
        if (_folderRepository.GetById(id) is null)
        {
            throw new InvalidOperationException($"Collection platform folder {id} was not found.");
        }

        _folderRepository.Delete(id);
    }

    public void TouchLastScanned(long collectionId) =>
        _collectionRepository.TouchLastScanned(collectionId);

    public string ResolvePlatformFolderAbsolutePath(RomCollection collection, CollectionPlatformFolder folder) =>
        CollectionPathResolver.ResolveAbsolutePath(
            collection.RootPath,
            folder.RelativeFolderPath);
}

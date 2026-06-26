namespace ROMerator.Core.RomCollections;

public sealed record CollectionFolderSyncMissingItem(
    long MappingId,
    string RelativeFolderPath,
    long PlatformId,
    string PlatformName);

public sealed record CollectionFolderSyncNewFolderItem(
    string FolderName,
    string FolderPath);

public sealed record CollectionFolderSyncPreview(
    int UnchangedCount,
    IReadOnlyList<CollectionFolderSyncMissingItem> MissingMappings,
    IReadOnlyList<CollectionFolderSyncNewFolderItem> NewFolders);

public sealed record CollectionFolderSyncPairing(
    long MissingMappingId,
    string NewFolderName);

public sealed record CollectionFolderRename(
    string OldRelativeFolderPath,
    string NewRelativeFolderPath,
    long PlatformId);

public sealed record CollectionFolderSyncResult(
    int UnchangedCount,
    int RenamedCount,
    int RemovedCount,
    int AddedUnmappedCount,
    IReadOnlyList<CollectionFolderRename> Renames,
    IReadOnlyList<string> RemovedFolderPaths,
    IReadOnlyList<string> AddedFolderPaths);

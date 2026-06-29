using ROMerator.Data.Entities;
using ROMerator.Data.Enums;

namespace ROMerator.Data.Repositories;

public sealed class GameFileUpsert
{
    public long CollectionId { get; init; }

    public long PlatformId { get; init; }

    public long CollectionPlatformFolderId { get; init; }

    public required string RelativePath { get; init; }

    public required string Filename { get; init; }

    public string? Extension { get; init; }

    public long Size { get; init; }

    public DateTime MtimeUtc { get; init; }

    public string? Sha1 { get; init; }

    public ContainerType ContainerType { get; init; } = ContainerType.None;
}

public sealed class ArchiveEntryUpsert
{
    public required string InnerPath { get; init; }

    public long Size { get; init; }

    public string? Sha1 { get; init; }
}

public enum GameFileUpsertResult
{
    Unchanged,
    Inserted,
    Updated
}

public sealed record GameFileUpsertOutcome(GameFileUpsertResult Result, long FileId);

public interface IGameFileRepository
{
    GameFile? GetByRelativePath(long collectionId, string relativePath);

    IReadOnlyList<string> GetActiveRelativePaths(long collectionId, long collectionPlatformFolderId);

    GameFileUpsertOutcome Upsert(GameFileUpsert file);

    void ReplaceArchiveEntries(long containerFileId, IReadOnlyList<ArchiveEntryUpsert> entries);

    int MarkMissing(long collectionId, long collectionPlatformFolderId, IReadOnlySet<string> activeRelativePaths);

    int RebaseRelativePaths(
        long collectionId,
        long collectionPlatformFolderId,
        string oldRelativeFolderPrefix,
        string newRelativeFolderPrefix);

    int ReassignPlatformForFolder(long collectionPlatformFolderId, long newPlatformId);

    IReadOnlyList<PlatformGameFile> GetByPlatformId(long platformId, bool includeMissing = false);

    IReadOnlyList<PlatformGameFile> GetByPlatformIdAndCollectionId(
        long platformId,
        long collectionId,
        bool includeMissing = false);

    IReadOnlyList<PlatformGameFile> GetByCollectionId(long collectionId, bool includeMissing = false);

    IReadOnlySet<long> GetPlatformIdsWithGameFiles(bool includeMissing = false);

    IReadOnlyList<ArchiveEntry> GetArchiveEntries(long containerFileId);

    IReadOnlyDictionary<long, string> GetPrimaryArchiveEntrySha1ByContainerFileIds(
        IReadOnlyList<long> containerFileIds);
}

using ROMerator.Data.Entities;
using ROMerator.Data.Enums;

namespace ROMerator.Data.Repositories;

public sealed class GameFileUpsert
{
    public long PlatformId { get; init; }

    public long ScanLocationId { get; init; }

    public required string AbsolutePath { get; init; }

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
    GameFile? GetByAbsolutePath(long platformId, string absolutePath);

    IReadOnlyList<string> GetActivePaths(long platformId, long scanLocationId);

    GameFileUpsertOutcome Upsert(GameFileUpsert file);

    void ReplaceArchiveEntries(long containerFileId, IReadOnlyList<ArchiveEntryUpsert> entries);

    int MarkMissing(long platformId, long scanLocationId, IReadOnlySet<string> activePaths);

    IReadOnlyList<PlatformGameFile> GetByPlatformId(long platformId, bool includeMissing = false);

    IReadOnlyList<ArchiveEntry> GetArchiveEntries(long containerFileId);
}

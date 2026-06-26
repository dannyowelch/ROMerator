using ROMerator.Data.Enums;

namespace ROMerator.Data.Repositories;

public sealed class RomSetMemberUpsert
{
    public long FileId { get; init; }

    public required string Role { get; init; }
}

public sealed class RomSetUpsert
{
    public RomSetType SetType { get; init; }

    public long PrimaryFileId { get; init; }

    public required string DisplayTitle { get; init; }

    public string? FolderPath { get; init; }

    public RomSetSource Source { get; init; } = RomSetSource.Auto;

    public IReadOnlyList<RomSetMemberUpsert> Members { get; init; } = [];
}

public sealed class PlatformRomSet
{
    public long Id { get; init; }

    public long CollectionId { get; init; }

    public long PlatformId { get; init; }

    public RomSetType SetType { get; init; }

    public long PrimaryFileId { get; init; }

    public required string DisplayTitle { get; init; }

    public string? FolderPath { get; init; }

    public RomSetSource Source { get; init; }

    public IReadOnlyList<RomSetMemberInfo> Members { get; init; } = [];
}

public sealed class RomSetMemberInfo
{
    public long FileId { get; init; }

    public required string Role { get; init; }
}

public sealed class RomSetMemberDetail
{
    public long FileId { get; init; }

    public required string Filename { get; init; }

    public required string AbsolutePath { get; init; }

    public required string Role { get; init; }
}

public interface IRomSetRepository
{
    void ReplaceAutoCollectionPlatformSets(long collectionId, long platformId, IReadOnlyList<RomSetUpsert> sets);

    IReadOnlyList<PlatformRomSet> GetByPlatformId(long platformId);

    IReadOnlyList<PlatformRomSet> GetByCollectionId(long collectionId);

    PlatformRomSet? GetById(long setId);

    PlatformRomSet? GetSetContainingFile(long platformId, long fileId);

    long CreateSet(long collectionId, long platformId, RomSetUpsert set);

    void UpdateSet(long setId, RomSetUpsert set);

    void DeleteSet(long setId);

    int RebaseFolderPaths(long collectionId, string oldRelativeFolderPrefix, string newRelativeFolderPrefix);

    int ReassignPlatformForFolder(long collectionPlatformFolderId, long newPlatformId);

    IReadOnlyList<RomSetMemberDetail> GetMemberDetails(long setId);

    IReadOnlyDictionary<long, IReadOnlyList<RomSetMemberDetail>> GetMemberDetailsBySetIds(IReadOnlyList<long> setIds);
}

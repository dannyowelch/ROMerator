namespace ROMerator.Data.Repositories;

public sealed record EntityFileStats(long EntityId, string Name, int FileCount, long TotalBytes);

public sealed record LabelCountStats(string Label, int Count, long TotalBytes);

public sealed record Sha1DuplicateStats(int DuplicateFileCount, int DuplicateGroupCount, long WastedBytes);

public sealed record RomSetCoverageStats(int RomSetCount, int FilesInSets, int StandaloneFiles);

public interface IStatisticsRepository
{
    IReadOnlyList<EntityFileStats> GetFileStatsByCollection();

    IReadOnlyList<EntityFileStats> GetFileStatsByPlatform();

    IReadOnlyList<LabelCountStats> GetExtensionBreakdown();

    IReadOnlyList<LabelCountStats> GetContainerTypeBreakdown();

    IReadOnlyList<LabelCountStats> GetFileStatusBreakdown();

    Sha1DuplicateStats GetFileSha1DuplicateStats();

    Sha1DuplicateStats GetInnerSha1DuplicateStats();

    RomSetCoverageStats GetRomSetCoverageStats();

    long GetTotalActiveBytes();

    int GetTotalActiveFileCount();
}

using ROMerator.Data.Entities;

namespace ROMerator.Data.Repositories;

public interface IScanLocationRepository
{
    IReadOnlyList<ScanLocation> GetByPlatformId(long platformId);

    ScanLocation? GetById(long id);

    bool PathExistsForPlatform(long platformId, string path, long? excludeId = null);

    long Insert(ScanLocation scanLocation);

    void Update(ScanLocation scanLocation);

    void Delete(long id);
}

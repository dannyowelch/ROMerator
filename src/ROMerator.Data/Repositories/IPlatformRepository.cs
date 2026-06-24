using ROMerator.Data.Entities;

namespace ROMerator.Data.Repositories;

public interface IPlatformRepository
{
    int Count();

    IReadOnlyList<Platform> GetAll();

    Platform? GetById(long id);

    bool SlugExists(string slug, long? excludeId = null);

    long Insert(Platform platform);

    void Update(Platform platform);

    void Delete(long id);
}

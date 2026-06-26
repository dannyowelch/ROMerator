using ROMerator.Data.Entities;
using ROMerator.Data.Repositories;

namespace ROMerator.Data.Seeding;

public sealed class PlatformSeeder(IPlatformRepository platformRepository)
{
    public void SeedIfEmpty(IReadOnlyList<DefaultPlatform> platforms)
    {
        if (platformRepository.Count() > 0)
        {
            return;
        }

        InsertMissingPlatforms(platforms, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
    }

    public void SeedMissing(IReadOnlyList<DefaultPlatform> platforms)
    {
        var existingSlugs = platformRepository.GetAll()
            .Select(platform => platform.Slug)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        InsertMissingPlatforms(platforms, existingSlugs);
    }

    private void InsertMissingPlatforms(
        IReadOnlyList<DefaultPlatform> platforms,
        ISet<string> existingSlugs)
    {
        var usedSlugs = new HashSet<string>(existingSlugs, StringComparer.OrdinalIgnoreCase);

        foreach (var platform in platforms)
        {
            if (existingSlugs.Contains(platform.EsDeFolderName))
            {
                continue;
            }

            var slug = CreateUniqueSlug(platform.EsDeFolderName, usedSlugs);
            usedSlugs.Add(slug);

            platformRepository.Insert(new Platform
            {
                Name = platform.Name,
                Slug = slug
            });
        }
    }

    private static string CreateUniqueSlug(string baseSlug, ISet<string> usedSlugs)
    {
        if (!usedSlugs.Contains(baseSlug))
        {
            return baseSlug;
        }

        var suffix = 2;
        while (usedSlugs.Contains($"{baseSlug}-{suffix}"))
        {
            suffix++;
        }

        return $"{baseSlug}-{suffix}";
    }
}

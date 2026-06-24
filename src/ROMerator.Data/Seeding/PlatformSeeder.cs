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

        var usedSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var platform in platforms)
        {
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

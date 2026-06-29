using ROMerator.Data;
using ROMerator.Data.Entities;
using ROMerator.Data.Repositories;
using ROMerator.Data.Seeding;

namespace ROMerator.Core.Platforms;

public sealed class PlatformService
{
    private readonly IPlatformRepository _platformRepository;
    private readonly PlatformSeeder _platformSeeder;

    public PlatformService(IPlatformRepository platformRepository, PlatformSeeder platformSeeder)
    {
        _platformRepository = platformRepository;
        _platformSeeder = platformSeeder;
    }

    public void EnsureDefaultPlatformsSeeded()
    {
        _platformSeeder.SeedIfEmpty(DefaultPlatforms.Platforms);
        _platformSeeder.SeedMissing(DefaultPlatforms.Platforms);
    }

    public IReadOnlyList<Platform> GetAllPlatforms() => _platformRepository.GetAll();

    public Platform? GetPlatform(long id) => _platformRepository.GetById(id);

    public Platform CreatePlatform(string name, string? slug = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Platform name is required.", nameof(name));
        }

        var resolvedSlug = string.IsNullOrWhiteSpace(slug)
            ? GenerateUniqueSlug(SlugHelper.FromName(name))
            : GenerateUniqueSlug(slug.Trim());

        var platform = new Platform
        {
            Name = name.Trim(),
            Slug = resolvedSlug
        };

        platform.Id = _platformRepository.Insert(platform);
        return platform;
    }

    public Platform UpdatePlatform(
        long id,
        string name,
        string slug,
        long? primaryCuratedCollectionId,
        long? primaryArchiveCollectionId,
        IReadOnlyList<string>? scanExtensions = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Platform name is required.", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(slug))
        {
            throw new ArgumentException("Platform slug is required.", nameof(slug));
        }

        var existing = _platformRepository.GetById(id)
            ?? throw new InvalidOperationException($"Platform {id} was not found.");

        var normalizedSlug = slug.Trim().ToLowerInvariant();
        if (_platformRepository.SlugExists(normalizedSlug, id))
        {
            throw new InvalidOperationException($"Slug '{normalizedSlug}' is already in use.");
        }

        existing.Name = name.Trim();
        existing.Slug = normalizedSlug;
        existing.PrimaryCuratedCollectionId = primaryCuratedCollectionId;
        existing.PrimaryArchiveCollectionId = primaryArchiveCollectionId;

        if (scanExtensions is not null)
        {
            var normalizedExtensions = PlatformSettingsService.NormalizeExtensions(scanExtensions);
            if (normalizedExtensions.Count == 0)
            {
                throw new ArgumentException("At least one scan extension is required.", nameof(scanExtensions));
            }

            existing.SettingsJson = PlatformSettingsService.SerializeSettings(new PlatformSettings
            {
                ScanExtensions = normalizedExtensions.ToList()
            });
        }

        _platformRepository.Update(existing);
        return existing;
    }

    public void SetPrimaryCollections(
        long platformId,
        long? primaryCuratedCollectionId,
        long? primaryArchiveCollectionId)
    {
        var existing = _platformRepository.GetById(platformId)
            ?? throw new InvalidOperationException($"Platform {platformId} was not found.");

        existing.PrimaryCuratedCollectionId = primaryCuratedCollectionId;
        existing.PrimaryArchiveCollectionId = primaryArchiveCollectionId;
        _platformRepository.Update(existing);
    }

    public void DeletePlatform(long id)
    {
        if (_platformRepository.GetById(id) is null)
        {
            throw new InvalidOperationException($"Platform {id} was not found.");
        }

        _platformRepository.Delete(id);
    }

    public string GenerateUniqueSlug(string baseSlug)
    {
        var normalized = string.IsNullOrWhiteSpace(baseSlug)
            ? "platform"
            : baseSlug.Trim().ToLowerInvariant();

        if (!_platformRepository.SlugExists(normalized))
        {
            return normalized;
        }

        var suffix = 2;
        while (_platformRepository.SlugExists($"{normalized}-{suffix}"))
        {
            suffix++;
        }

        return $"{normalized}-{suffix}";
    }
}

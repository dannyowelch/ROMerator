using ROMerator.Data.Entities;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.ScanLocations;

public sealed class ScanLocationService
{
    private readonly IScanLocationRepository _scanLocationRepository;

    public ScanLocationService(IScanLocationRepository scanLocationRepository)
    {
        _scanLocationRepository = scanLocationRepository;
    }

    public IReadOnlyList<ScanLocation> GetScanLocations(long platformId) =>
        _scanLocationRepository.GetByPlatformId(platformId);

    public ScanLocation AddScanLocation(long platformId, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Scan folder path is required.", nameof(path));
        }

        var normalizedPath = NormalizePath(path);
        if (_scanLocationRepository.PathExistsForPlatform(platformId, normalizedPath))
        {
            throw new InvalidOperationException("This scan folder is already configured for the platform.");
        }

        var nextPriority = _scanLocationRepository.GetByPlatformId(platformId).Count;
        var scanLocation = new ScanLocation
        {
            PlatformId = platformId,
            Path = normalizedPath,
            Priority = nextPriority,
            Enabled = true,
            TierHint = ScanLocationTierHint.Neutral
        };

        scanLocation.Id = _scanLocationRepository.Insert(scanLocation);
        return scanLocation;
    }

    public ScanLocation UpdateScanLocation(
        long id,
        int priority,
        bool enabled,
        ScanLocationTierHint tierHint)
    {
        var existing = _scanLocationRepository.GetById(id)
            ?? throw new InvalidOperationException($"Scan location {id} was not found.");

        existing.Priority = priority;
        existing.Enabled = enabled;
        existing.TierHint = tierHint;

        _scanLocationRepository.Update(existing);
        return existing;
    }

    public void DeleteScanLocation(long id)
    {
        if (_scanLocationRepository.GetById(id) is null)
        {
            throw new InvalidOperationException($"Scan location {id} was not found.");
        }

        _scanLocationRepository.Delete(id);
    }

    private static string NormalizePath(string path)
    {
        var trimmed = path.Trim();
        try
        {
            return Path.GetFullPath(trimmed);
        }
        catch
        {
            return trimmed;
        }
    }
}

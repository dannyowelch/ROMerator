using ROMerator.Data.Enums;

namespace ROMerator.Data.Entities;

public sealed class ScanLocation
{
    public long Id { get; set; }

    public long PlatformId { get; set; }

    public required string Path { get; set; }

    public string Description { get; set; } = string.Empty;

    public int Priority { get; set; }

    public bool Enabled { get; set; } = true;

    public ScanLocationTierHint TierHint { get; set; } = ScanLocationTierHint.Neutral;

    public DateTime CreatedAt { get; set; }
}

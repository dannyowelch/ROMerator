using ROMerator.Data.Enums;

namespace ROMerator.Data.Entities;

public sealed class CollectionPlatformFolder
{
    public long Id { get; set; }

    public long CollectionId { get; set; }

    public long PlatformId { get; set; }

    public required string RelativeFolderPath { get; set; }

    public int Priority { get; set; }

    public bool Enabled { get; set; } = true;

    public ScanLocationTierHint TierHint { get; set; } = ScanLocationTierHint.Neutral;

    public DateTime CreatedAt { get; set; }
}

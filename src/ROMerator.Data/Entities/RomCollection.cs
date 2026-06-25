using ROMerator.Data.Enums;

namespace ROMerator.Data.Entities;

public sealed class RomCollection
{
    public long Id { get; set; }

    public required string Name { get; set; }

    public required string RootPath { get; set; }

    public string Description { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    public DateTime? LastScannedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

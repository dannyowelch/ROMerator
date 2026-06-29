namespace ROMerator.Data.Entities;

public sealed class Platform
{
    public long Id { get; set; }

    public required string Name { get; set; }

    public required string Slug { get; set; }

    public long? PrimaryCuratedCollectionId { get; set; }

    public long? PrimaryArchiveCollectionId { get; set; }

    public string? SettingsJson { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

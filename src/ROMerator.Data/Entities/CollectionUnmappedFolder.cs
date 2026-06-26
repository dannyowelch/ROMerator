namespace ROMerator.Data.Entities;

public sealed class CollectionUnmappedFolder
{
    public long Id { get; set; }

    public long CollectionId { get; set; }

    public required string RelativeFolderPath { get; set; }

    public DateTime CreatedAt { get; set; }
}

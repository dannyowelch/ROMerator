namespace ROMerator.Data.Entities;

public sealed class ArchiveEntry
{
    public long Id { get; set; }

    public long ContainerFileId { get; set; }

    public required string InnerPath { get; set; }

    public long Size { get; set; }

    public string? Sha1 { get; set; }
}

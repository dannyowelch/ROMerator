using ROMerator.Data.Enums;

namespace ROMerator.Data.Entities;

public sealed class GameFile
{
    public long Id { get; set; }

    public long CollectionId { get; set; }

    public long PlatformId { get; set; }

    public long CollectionPlatformFolderId { get; set; }

    public required string RelativePath { get; set; }

    public required string Filename { get; set; }

    public string? Extension { get; set; }

    public long Size { get; set; }

    public DateTime MtimeUtc { get; set; }

    public string? Sha1 { get; set; }

    public ContainerType ContainerType { get; set; } = ContainerType.None;

    public FileStatus Status { get; set; } = FileStatus.Active;

    public DateTime LastScannedAt { get; set; }
}

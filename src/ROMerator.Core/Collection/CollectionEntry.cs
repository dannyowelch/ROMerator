using ROMerator.Data.Enums;

namespace ROMerator.Core.Collection;

public sealed class CollectionEntry
{
    public long FileId { get; init; }

    public required string GameTitle { get; init; }

    public required string Filename { get; init; }

    public long SizeBytes { get; init; }

    public required string AbsolutePath { get; init; }

    public string? Sha1 { get; init; }

    public ContainerType ContainerType { get; init; }

    public FileStatus Status { get; init; }

    public string? ScanLocationPath { get; init; }

    public int ArchiveEntryCount { get; init; }

    public DuplicateKind DuplicateKind { get; set; }
}

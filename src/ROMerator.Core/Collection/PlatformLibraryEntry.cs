using ROMerator.Data.Entities;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Collection;

public sealed class PlatformLibraryEntry
{
    public long FileId { get; init; }

    public long CollectionId { get; init; }

    public long? RomSetId { get; init; }

    public required string GameTitle { get; init; }

    public required string Filename { get; init; }

    public long SizeBytes { get; init; }

    public required string AbsolutePath { get; init; }

    public string? FolderPath { get; init; }

    public string? Sha1 { get; init; }

    public string? ContainerSha1 { get; init; }

    public string? PrimaryInnerSha1 { get; init; }

    public ContainerType ContainerType { get; init; }

    public FileStatus Status { get; init; }

    public string? CollectionName { get; init; }

    public string? PlatformName { get; init; }

    public long PlatformId { get; init; }

    public int ArchiveEntryCount { get; init; }

    public RomSetType? RomSetType { get; init; }

    public RomSetSource? RomSetSource { get; init; }

    public int RomSetMemberCount { get; init; }

    public DuplicateKind DuplicateKind { get; set; }

    public string SearchText { get; init; } = string.Empty;
}

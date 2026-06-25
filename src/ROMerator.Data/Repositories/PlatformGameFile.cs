using ROMerator.Data.Entities;

namespace ROMerator.Data.Repositories;

public sealed class PlatformGameFile
{
    public required GameFile File { get; init; }

    public required string CollectionName { get; init; }

    public required string CollectionRootPath { get; init; }

    public string? PlatformName { get; init; }

    public int ArchiveEntryCount { get; init; }
}

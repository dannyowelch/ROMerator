using ROMerator.Data.Entities;

namespace ROMerator.Data.Repositories;

public sealed class PlatformGameFile
{
    public required GameFile File { get; init; }

    public string? ScanLocationPath { get; init; }

    public string? ScanLocationDescription { get; init; }

    public int ArchiveEntryCount { get; init; }
}

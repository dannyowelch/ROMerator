namespace ROMerator.Core.Scanning;

public enum ScanPhase
{
    Starting,
    ScanningLocation,
    LocationUnavailable,
    Hashing,
    GroupingSets,
    Completed,
    Cancelled,
    Failed
}

public sealed class ScanProgress
{
    public ScanPhase Phase { get; init; }

    public string? CurrentPath { get; init; }

    public string? ScanLocationPath { get; init; }

    public int FilesProcessed { get; init; }

    public int FilesAdded { get; init; }

    public int FilesUpdated { get; init; }

    public int ArchiveEntriesFound { get; init; }

    public int FilesMarkedMissing { get; init; }

    public int LocationsSkippedOffline { get; init; }

    public int RomSetsGrouped { get; init; }

    public int Errors { get; init; }
}

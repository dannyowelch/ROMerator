namespace ROMerator.Core.Scanning;

public sealed class ScanResult
{
    public int FilesDiscovered { get; init; }

    public int FilesAdded { get; init; }

    public int FilesUpdated { get; init; }

    public int FilesUnchanged { get; init; }

    public int ArchiveEntriesFound { get; init; }

    public int FilesMarkedMissing { get; init; }

    public int LocationsSkippedOffline { get; init; }

    public int RomSetsGrouped { get; init; }

    public int Errors { get; init; }

    public bool WasCancelled { get; init; }
}

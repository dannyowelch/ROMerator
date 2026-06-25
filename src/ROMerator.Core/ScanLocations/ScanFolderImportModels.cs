namespace ROMerator.Core.ScanLocations;

public sealed class ScanFolderImportPreviewItem
{
    public required string FolderName { get; init; }

    public required string FolderPath { get; init; }

    public long? SuggestedPlatformId { get; init; }

    public string? SuggestedPlatformName { get; init; }

    public string? MatchReason { get; init; }

    public bool IsPlaceholderFolder { get; init; }

    public string? PlaceholderReason { get; init; }

    public bool SuggestImport => SuggestedPlatformId is not null && !IsPlaceholderFolder;
}

public sealed class ScanFolderImportRequestItem
{
    public required string FolderPath { get; init; }

    public long? PlatformId { get; init; }
}

public sealed record BulkScanFolderImportResult(
    int AddedCount,
    int SkippedDuplicateCount,
    int SkippedCount,
    IReadOnlyList<string> Errors);

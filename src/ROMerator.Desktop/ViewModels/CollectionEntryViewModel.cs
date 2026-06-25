using ROMerator.Core.Collection;
using ROMerator.Data.Enums;

namespace ROMerator.Desktop.ViewModels;

public sealed class CollectionEntryViewModel
{
    public required long FileId { get; init; }

    public required string GameTitle { get; init; }

    public required string Filename { get; init; }

    public required string SizeDisplay { get; init; }

    public required string AbsolutePath { get; init; }

    public required string Sha1Display { get; init; }

    public required string ContainerDisplay { get; init; }

    public required string StatusDisplay { get; init; }

    public required string SourceDisplay { get; init; }

    public required string DuplicateLabel { get; init; }

    public DuplicateKind DuplicateKind { get; init; }

    public long? RomSetId { get; init; }

    public Data.Enums.RomSetType? SetType { get; init; }

    public RomSetSource? RomSetSource { get; init; }

    public bool HasRomSet => RomSetId.HasValue;

    public static CollectionEntryViewModel FromEntry(CollectionEntry entry)
    {
        return new CollectionEntryViewModel
        {
            FileId = entry.FileId,
            RomSetId = entry.RomSetId,
            SetType = entry.RomSetType,
            RomSetSource = entry.RomSetSource,
            GameTitle = entry.GameTitle,
            Filename = entry.Filename,
            SizeDisplay = FileSizeFormatter.Format(entry.SizeBytes),
            AbsolutePath = entry.AbsolutePath,
            Sha1Display = string.IsNullOrWhiteSpace(entry.Sha1) ? "—" : entry.Sha1,
            ContainerDisplay = FormatContainer(entry),
            StatusDisplay = entry.Status == ROMerator.Data.Enums.FileStatus.Missing ? "Missing" : "Active",
            SourceDisplay = FormatSource(entry),
            DuplicateKind = entry.DuplicateKind,
            DuplicateLabel = entry.DuplicateKind switch
            {
                DuplicateKind.Hash => "Hash duplicate",
                DuplicateKind.SimilarFilename => "Similar title",
                _ => string.Empty
            }
        };
    }

    private static string FormatSource(CollectionEntry entry)
    {
        if (!string.IsNullOrWhiteSpace(entry.ScanLocationDescription))
        {
            return entry.ScanLocationDescription;
        }

        if (!string.IsNullOrWhiteSpace(entry.ScanLocationPath))
        {
            return entry.ScanLocationPath;
        }

        return "—";
    }

    private static string FormatContainer(CollectionEntry entry)
    {
        if (entry.RomSetType == Data.Enums.RomSetType.Folder)
        {
            var fileCount = entry.RomSetMemberCount > 0 ? entry.RomSetMemberCount : 1;
            return $"Folder ({fileCount} files)";
        }

        if (entry.RomSetType == Data.Enums.RomSetType.CueBin)
        {
            var fileCount = entry.RomSetMemberCount > 0 ? entry.RomSetMemberCount : 2;
            return $"CUE set ({fileCount} files)";
        }

        if (entry.RomSetType == Data.Enums.RomSetType.Archive)
        {
            return entry.ContainerType switch
            {
                ROMerator.Data.Enums.ContainerType.Zip => "CUE set in ZIP",
                ROMerator.Data.Enums.ContainerType.SevenZip => "CUE set in 7z",
                _ => "CUE set in archive"
            };
        }

        return entry.ContainerType switch
        {
            ROMerator.Data.Enums.ContainerType.Zip => entry.ArchiveEntryCount > 0
                ? $"ZIP ({entry.ArchiveEntryCount} inner)"
                : "ZIP",
            ROMerator.Data.Enums.ContainerType.SevenZip => entry.ArchiveEntryCount > 0
                ? $"7z ({entry.ArchiveEntryCount} inner)"
                : "7z",
            _ => "Loose"
        };
    }
}

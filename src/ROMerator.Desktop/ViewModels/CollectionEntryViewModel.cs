using System.IO;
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

    public string? PlatformDisplay { get; init; }

    public required string DuplicateLabel { get; init; }

    public DuplicateKind DuplicateKind { get; init; }

    public long? RomSetId { get; init; }

    public Data.Enums.RomSetType? SetType { get; init; }

    public RomSetSource? RomSetSource { get; init; }

    public long PlatformId { get; init; }

    public bool HasRomSet => RomSetId.HasValue;

    public static CollectionEntryViewModel FromEntry(PlatformLibraryEntry entry, bool showPlatformColumn)
    {
        return new CollectionEntryViewModel
        {
            FileId = entry.FileId,
            RomSetId = entry.RomSetId,
            SetType = entry.RomSetType,
            RomSetSource = entry.RomSetSource,
            PlatformId = entry.PlatformId,
            GameTitle = entry.GameTitle,
            Filename = entry.Filename,
            SizeDisplay = FileSizeFormatter.Format(entry.SizeBytes),
            AbsolutePath = entry.AbsolutePath,
            Sha1Display = string.IsNullOrWhiteSpace(entry.Sha1) ? "—" : entry.Sha1,
            ContainerDisplay = FormatContainer(entry),
            StatusDisplay = entry.Status == FileStatus.Missing ? "Missing" : "Active",
            SourceDisplay = showPlatformColumn
                ? entry.CollectionName ?? "—"
                : entry.PlatformName ?? "—",
            PlatformDisplay = entry.PlatformName,
            DuplicateKind = entry.DuplicateKind,
            DuplicateLabel = entry.DuplicateKind switch
            {
                DuplicateKind.ContainerHash => "Container duplicate",
                DuplicateKind.InnerHash => "Content duplicate",
                DuplicateKind.SimilarFilename => "Similar title",
                _ => string.Empty
            }
        };
    }

    private static string FormatContainer(PlatformLibraryEntry entry)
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

        if (entry.RomSetType == Data.Enums.RomSetType.M3u)
        {
            var discCount = entry.RomSetMemberCount > 1 ? entry.RomSetMemberCount - 1 : 1;
            return $"M3U ({discCount} disc{(discCount == 1 ? string.Empty : "s")})";
        }

        if (entry.RomSetType == Data.Enums.RomSetType.Archive)
        {
            return entry.ContainerType switch
            {
                ContainerType.Zip => "CUE set in ZIP",
                ContainerType.SevenZip => "CUE set in 7z",
                _ => "CUE set in archive"
            };
        }

        return entry.ContainerType switch
        {
            ContainerType.Zip => entry.ArchiveEntryCount > 0
                ? $"ZIP ({entry.ArchiveEntryCount} inner)"
                : "ZIP",
            ContainerType.SevenZip => entry.ArchiveEntryCount > 0
                ? $"7z ({entry.ArchiveEntryCount} inner)"
                : "7z",
            _ => FormatStandaloneFileType(entry.Filename)
        };
    }

    private static string FormatStandaloneFileType(string filename)
    {
        var extension = Path.GetExtension(filename);
        return string.IsNullOrEmpty(extension)
            ? "Unknown"
            : extension.TrimStart('.').ToUpperInvariant();
    }
}

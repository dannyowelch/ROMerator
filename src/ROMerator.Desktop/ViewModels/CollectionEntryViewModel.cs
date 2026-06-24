using ROMerator.Core.Collection;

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

    public required string DuplicateLabel { get; init; }

    public DuplicateKind DuplicateKind { get; init; }

    public static CollectionEntryViewModel FromEntry(CollectionEntry entry)
    {
        return new CollectionEntryViewModel
        {
            FileId = entry.FileId,
            GameTitle = entry.GameTitle,
            Filename = entry.Filename,
            SizeDisplay = FileSizeFormatter.Format(entry.SizeBytes),
            AbsolutePath = entry.AbsolutePath,
            Sha1Display = string.IsNullOrWhiteSpace(entry.Sha1) ? "—" : entry.Sha1,
            ContainerDisplay = FormatContainer(entry),
            StatusDisplay = entry.Status == ROMerator.Data.Enums.FileStatus.Missing ? "Missing" : "Active",
            DuplicateKind = entry.DuplicateKind,
            DuplicateLabel = entry.DuplicateKind switch
            {
                DuplicateKind.Hash => "Hash duplicate",
                DuplicateKind.NameAndSize => "Name+size duplicate",
                _ => string.Empty
            }
        };
    }

    private static string FormatContainer(CollectionEntry entry)
    {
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

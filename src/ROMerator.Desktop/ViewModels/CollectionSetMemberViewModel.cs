namespace ROMerator.Desktop.ViewModels;

public sealed class CollectionSetMemberViewModel
{
    public required long FileId { get; init; }

    public required string Filename { get; init; }

    public required string AbsolutePath { get; init; }

    public required string Role { get; init; }

    public bool IsPrimary => string.Equals(Role, "primary", StringComparison.OrdinalIgnoreCase);
}

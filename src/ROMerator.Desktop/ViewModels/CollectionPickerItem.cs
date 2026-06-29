namespace ROMerator.Desktop.ViewModels;

public sealed class CollectionPickerItem
{
    public long? CollectionId { get; init; }

    public required string DisplayName { get; init; }

    public static CollectionPickerItem CreateNone() =>
        new() { CollectionId = null, DisplayName = "(None)" };
}

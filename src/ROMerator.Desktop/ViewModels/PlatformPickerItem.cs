namespace ROMerator.Desktop.ViewModels;

public sealed class PlatformPickerItem
{
    public long? PlatformId { get; init; }

    public required string DisplayName { get; init; }

    public static PlatformPickerItem CreateNone() =>
        new() { PlatformId = null, DisplayName = "(Do not import)" };

    public static PlatformPickerItem CreateUnassigned() =>
        new() { PlatformId = null, DisplayName = "(Select platform)" };
}

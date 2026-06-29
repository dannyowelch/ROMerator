using CommunityToolkit.Mvvm.ComponentModel;

namespace ROMerator.Desktop.ViewModels;

public partial class PlatformPrimaryCollectionRowViewModel : ObservableObject
{
    public required long PlatformId { get; init; }

    public required string PlatformName { get; init; }

    [ObservableProperty]
    private CollectionPickerItem? _selectedCuratedCollection;

    [ObservableProperty]
    private CollectionPickerItem? _selectedArchiveCollection;
}

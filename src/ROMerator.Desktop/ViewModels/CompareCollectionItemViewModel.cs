using CommunityToolkit.Mvvm.ComponentModel;

namespace ROMerator.Desktop.ViewModels;

public sealed partial class CompareCollectionItemViewModel : ObservableObject
{
    public required long CollectionId { get; init; }

    public required string DisplayName { get; init; }

    [ObservableProperty]
    private bool _isSelected;
}

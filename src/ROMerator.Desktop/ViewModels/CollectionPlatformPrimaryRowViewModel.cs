using CommunityToolkit.Mvvm.ComponentModel;

namespace ROMerator.Desktop.ViewModels;

public partial class CollectionPlatformPrimaryRowViewModel : ObservableObject
{
    public required long PlatformId { get; init; }

    public required string PlatformName { get; init; }

    [ObservableProperty]
    private bool _isPrimaryCurated;

    [ObservableProperty]
    private bool _isPrimaryArchive;

    public Action? Changed { get; set; }

    partial void OnIsPrimaryCuratedChanged(bool value) => Changed?.Invoke();

    partial void OnIsPrimaryArchiveChanged(bool value) => Changed?.Invoke();
}

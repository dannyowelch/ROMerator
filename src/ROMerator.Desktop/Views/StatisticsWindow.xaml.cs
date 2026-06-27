using System.Windows;
using ROMerator.Desktop.ViewModels;

namespace ROMerator.Desktop.Views;

public partial class StatisticsWindow : Window
{
    private readonly StatisticsViewModel _viewModel;

    public StatisticsWindow(StatisticsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await _viewModel.LoadAsync();
    }
}

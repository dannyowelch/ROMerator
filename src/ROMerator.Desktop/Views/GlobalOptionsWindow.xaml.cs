using System.Windows;
using ROMerator.Desktop.ViewModels;

namespace ROMerator.Desktop.Views;

public partial class GlobalOptionsWindow : Window
{
    private readonly GlobalOptionsViewModel _viewModel;

    public GlobalOptionsWindow(GlobalOptionsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.TryValidate(out var errorMessage))
        {
            MessageBox.Show(
                errorMessage,
                "Global Options",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        _viewModel.SaveCommand.Execute(null);
        DialogResult = true;
        Close();
    }
}

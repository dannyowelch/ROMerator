using System.Windows;
using OxyPlot;
using OxyPlot.Wpf;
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

    private void PlotView_OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not PlotView plotView)
        {
            return;
        }

        var controller = new PlotController();
        controller.UnbindAll();
        controller.BindMouseEnter(OxyPlot.PlotCommands.HoverPointsOnlyTrack);
        plotView.Controller = controller;
    }
}

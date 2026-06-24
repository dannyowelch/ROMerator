using System.Windows;
using ROMerator.Core.Platforms;
using ROMerator.Core.ScanLocations;
using ROMerator.Data;
using ROMerator.Data.Repositories;
using ROMerator.Data.Seeding;
using ROMerator.Desktop.Services;
using ROMerator.Desktop.ViewModels;

namespace ROMerator.Desktop;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        var databasePath = DatabasePaths.GetDefaultDatabasePath();
        DatabaseInitializer.Initialize(databasePath);

        var connectionFactory = new SqliteConnectionFactory(databasePath);
        var platformRepository = new PlatformRepository(connectionFactory);
        var scanLocationRepository = new ScanLocationRepository(connectionFactory);
        var platformSeeder = new PlatformSeeder(platformRepository);
        var platformService = new PlatformService(platformRepository, platformSeeder);
        var scanLocationService = new ScanLocationService(scanLocationRepository);
        platformService.EnsureDefaultPlatformsSeeded();

        var viewModel = new MainViewModel(platformService, scanLocationService, new WindowsFolderPicker());
        viewModel.SetDatabasePath(databasePath);
        viewModel.LoadPlatforms();

        DataContext = viewModel;
    }
}

using System.Windows;
using ROMerator.Core.Platforms;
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
        var platformSeeder = new PlatformSeeder(platformRepository);
        var platformService = new PlatformService(platformRepository, platformSeeder);
        platformService.EnsureDefaultPlatformsSeeded();

        var viewModel = new MainViewModel(platformService, new WindowsFolderPicker());
        viewModel.SetDatabasePath(databasePath);
        viewModel.LoadPlatforms();

        DataContext = viewModel;
    }
}

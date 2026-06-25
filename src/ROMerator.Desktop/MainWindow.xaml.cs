using System.Windows;
using ROMerator.Core.Collection;
using ROMerator.Core.Platforms;
using ROMerator.Core.Scanning;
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
        var gameFileRepository = new GameFileRepository(connectionFactory);
        var platformSeeder = new PlatformSeeder(platformRepository);
        var platformService = new PlatformService(platformRepository, platformSeeder);
        var scanLocationService = new ScanLocationService(scanLocationRepository);
        var bulkImportService = new BulkScanFolderImportService(platformService, scanLocationService);
        var scanService = new ScanService(platformService, scanLocationService, gameFileRepository);
        var collectionService = new CollectionService(gameFileRepository);
        var folderPicker = new WindowsFolderPicker();
        platformService.EnsureDefaultPlatformsSeeded();

        var viewModel = new MainViewModel(
            platformService,
            scanLocationService,
            scanService,
            collectionService,
            folderPicker,
            new BulkImportWizardLauncher(bulkImportService, platformService, folderPicker));
        viewModel.SetDatabasePath(databasePath);
        viewModel.LoadPlatforms();

        DataContext = viewModel;
    }
}

using System.Windows;
using System.Windows.Controls;
using ROMerator.Core.Collection;
using ROMerator.Core.Options;
using ROMerator.Core.Platforms;
using ROMerator.Core.RomSets;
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
        var romSetRepository = new RomSetRepository(connectionFactory);
        var globalOptionsRepository = new GlobalOptionsRepository(connectionFactory);
        var platformSeeder = new PlatformSeeder(platformRepository);
        var platformService = new PlatformService(platformRepository, platformSeeder);
        var scanLocationService = new ScanLocationService(scanLocationRepository);
        var globalOptionsService = new GlobalOptionsService(globalOptionsRepository);
        var bulkImportService = new BulkScanFolderImportService(platformService, scanLocationService);
        var romSetGroupingService = new RomSetGroupingService(
            scanLocationService,
            gameFileRepository,
            romSetRepository);
        var scanService = new ScanService(
            platformService,
            scanLocationService,
            gameFileRepository,
            romSetGroupingService,
            globalOptionsService);
        var collectionService = new CollectionService(gameFileRepository, romSetRepository);
        var romSetManagementService = new RomSetManagementService(romSetRepository, gameFileRepository);
        var folderPicker = new WindowsFolderPicker();
        platformService.EnsureDefaultPlatformsSeeded();

        var viewModel = new MainViewModel(
            platformService,
            scanLocationService,
            scanService,
            collectionService,
            romSetManagementService,
            globalOptionsService,
            folderPicker,
            new BulkImportWizardLauncher(bulkImportService, platformService, folderPicker));
        viewModel.SetDatabasePath(databasePath);
        viewModel.LoadPlatforms();

        DataContext = viewModel;
    }

    private void CollectionDataGrid_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel || sender is not DataGrid dataGrid)
        {
            return;
        }

        var selectedEntries = dataGrid.SelectedItems
            .OfType<CollectionEntryViewModel>()
            .ToList();

        var primarySelection = dataGrid.SelectedItem as CollectionEntryViewModel;
        var selectedFileIds = selectedEntries
            .Select(entry => entry.FileId)
            .Distinct()
            .ToList();

        viewModel.UpdateCollectionSelection(primarySelection, selectedFileIds);
    }
}

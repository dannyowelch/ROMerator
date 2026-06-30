using System.Windows;
using System.Windows.Controls;
using ROMerator.Core.Collection;
using ROMerator.Core.Options;
using ROMerator.Core.Platforms;
using ROMerator.Core.RomCollections;
using ROMerator.Core.RomSets;
using ROMerator.Core.Scanning;
using ROMerator.Core.Statistics;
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
        var romCollectionRepository = new RomCollectionRepository(connectionFactory);
        var collectionPlatformFolderRepository = new CollectionPlatformFolderRepository(connectionFactory);
        var collectionUnmappedFolderRepository = new CollectionUnmappedFolderRepository(connectionFactory);
        var gameFileRepository = new GameFileRepository(connectionFactory);
        var romSetRepository = new RomSetRepository(connectionFactory);
        var globalOptionsRepository = new GlobalOptionsRepository(connectionFactory);
        var platformSeeder = new PlatformSeeder(platformRepository);
        var platformService = new PlatformService(platformRepository, platformSeeder);
        var collectionService = new RomCollectionService(
            romCollectionRepository,
            collectionPlatformFolderRepository,
            collectionUnmappedFolderRepository,
            gameFileRepository,
            romSetRepository);
        var folderSyncService = new CollectionFolderSyncService(collectionService, platformService);
        var folderRefreshLauncher = new CollectionFolderRefreshLauncher(folderSyncService);
        var globalOptionsService = new GlobalOptionsService(globalOptionsRepository);
        var importService = new RomCollectionImportService(platformService, collectionService);
        var romSetGroupingService = new RomSetGroupingService(
            collectionService,
            gameFileRepository,
            romSetRepository);
        var scanService = new ScanService(
            platformService,
            collectionService,
            gameFileRepository,
            romSetGroupingService,
            globalOptionsService);
        var libraryService = new PlatformLibraryService(gameFileRepository, romSetRepository);
        var compareService = new CollectionCompareService(libraryService);
        var romSetManagementService = new RomSetManagementService(romSetRepository, gameFileRepository);
        var statisticsRepository = new StatisticsRepository(connectionFactory);
        var statisticsService = new CollectionStatisticsService(statisticsRepository, libraryService);
        var folderPicker = new WindowsFolderPicker();
        platformService.EnsureDefaultPlatformsSeeded();
        var platformPrimaryCollectionsEditorLauncher =
            new PlatformPrimaryCollectionsEditorLauncher(platformService, collectionService);
        var platformCollectionCompareLauncher =
            new PlatformCollectionCompareLauncher(compareService, collectionService);

        var viewModel = new MainViewModel(
            platformService,
            collectionService,
            importService,
            folderSyncService,
            folderRefreshLauncher,
            scanService,
            libraryService,
            romSetManagementService,
            globalOptionsService,
            statisticsService,
            folderPicker,
            new BulkImportWizardLauncher(importService, platformService, folderPicker),
            platformPrimaryCollectionsEditorLauncher,
            platformCollectionCompareLauncher);
        viewModel.SetDatabasePath(databasePath);
        viewModel.LoadRomCollections();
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

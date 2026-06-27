using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OxyPlot;
using ROMerator.Core.Collection;
using ROMerator.Core.Statistics;
using ROMerator.Desktop.Charts;

namespace ROMerator.Desktop.ViewModels;

public partial class StatisticsViewModel : ObservableObject
{
    private readonly CollectionStatisticsService _statisticsService;
    private CancellationTokenSource? _loadCancellation;

    public StatisticsViewModel(CollectionStatisticsService statisticsService)
    {
        _statisticsService = statisticsService;
    }

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _statusMessage = "Loading statistics…";

    [ObservableProperty]
    private string _summaryHeadline = string.Empty;

    [ObservableProperty]
    private string _storageSummaryText = string.Empty;

    [ObservableProperty]
    private string _duplicateSummaryText = string.Empty;

    [ObservableProperty]
    private string _romSetSummaryText = string.Empty;

    [ObservableProperty]
    private PlotModel? _itemsPerCollectionChart;

    [ObservableProperty]
    private PlotModel? _itemsPerPlatformChart;

    [ObservableProperty]
    private PlotModel? _storagePerCollectionChart;

    [ObservableProperty]
    private PlotModel? _storagePerPlatformChart;

    [ObservableProperty]
    private PlotModel? _extensionChart;

    [ObservableProperty]
    private PlotModel? _containerTypeChart;

    [ObservableProperty]
    private PlotModel? _fileStatusChart;

    [ObservableProperty]
    private PlotModel? _duplicateKindChart;

    [ObservableProperty]
    private PlotModel? _platformDuplicatesChart;

    [ObservableProperty]
    private PlotModel? _storageBreakdownChart;

    [ObservableProperty]
    private PlotModel? _romSetCoverageChart;

    public async Task LoadAsync()
    {
        _loadCancellation?.Cancel();
        _loadCancellation = new CancellationTokenSource();
        var cancellationToken = _loadCancellation.Token;

        IsLoading = true;
        StatusMessage = "Loading statistics…";

        try
        {
            var progress = new Progress<string>(message =>
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    StatusMessage = message;
                }
            });

            var snapshot = await Task.Run(
                () => _statisticsService.BuildSnapshot(progress),
                cancellationToken);

            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            ApplySnapshot(snapshot);
            StatusMessage = "Statistics updated.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Statistics load cancelled.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to load statistics: {ex.Message}";
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                IsLoading = false;
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        await LoadAsync();
    }

    private bool CanRefresh() => !IsLoading;

    partial void OnIsLoadingChanged(bool value) => RefreshCommand.NotifyCanExecuteChanged();

    private void ApplySnapshot(CollectionStatisticsSnapshot snapshot)
    {
        SummaryHeadline = $"{snapshot.TotalActiveFiles:N0} active files across " +
                          $"{snapshot.CollectionStats.Count(c => c.FileCount > 0)} collections and " +
                          $"{snapshot.PlatformStats.Count(p => p.FileCount > 0)} platforms";

        var totalStorage = FileSizeFormatter.Format(snapshot.Storage.TotalActiveBytes);
        var recoverable = FileSizeFormatter.Format(
            snapshot.Storage.ContainerDuplicateWastedBytes + snapshot.Storage.InnerDuplicateWastedBytes);
        var unique = FileSizeFormatter.Format(snapshot.Storage.EffectiveUniqueBytes);

        StorageSummaryText =
            $"Total storage: {totalStorage}. Unique equivalent: {unique}. Recoverable from hash duplicates: {recoverable}.";

        DuplicateSummaryText =
            $"{snapshot.DuplicateSummary.ContainerHashCount:N0} container hash, " +
            $"{snapshot.DuplicateSummary.InnerHashCount:N0} inner hash, and " +
            $"{snapshot.DuplicateSummary.SimilarFilenameCount:N0} similar-title duplicates detected.";

        RomSetSummaryText =
            $"{snapshot.RomSetCoverage.RomSetCount:N0} ROM sets covering " +
            $"{snapshot.RomSetCoverage.FilesInSets:N0} files; " +
            $"{snapshot.RomSetCoverage.StandaloneFiles:N0} standalone files.";

        ItemsPerCollectionChart = StatisticsChartBuilder.CreateHorizontalBarChart(
            "Files per collection",
            snapshot.CollectionStats
                .Where(item => item.FileCount > 0)
                .OrderByDescending(item => item.FileCount)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .Select(item => (item.Name, (double)item.FileCount))
                .ToList(),
            "Files");

        ItemsPerPlatformChart = StatisticsChartBuilder.CreateHorizontalBarChart(
            "Files per platform (top 12)",
            snapshot.PlatformStats
                .Where(item => item.FileCount > 0)
                .OrderByDescending(item => item.FileCount)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .Take(12)
                .Select(item => (item.Name, (double)item.FileCount))
                .ToList(),
            "Files",
            maxItems: 12);

        StoragePerCollectionChart = StatisticsChartBuilder.CreateHorizontalBarChart(
            "Storage per collection (GB)",
            snapshot.CollectionStats
                .Where(item => item.TotalBytes > 0)
                .OrderByDescending(item => item.TotalBytes)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .Select(item => (item.Name, item.TotalBytes / 1_073_741_824.0))
                .ToList(),
            "GB",
            valueLabelFormat: "{0:0.#}");

        StoragePerPlatformChart = StatisticsChartBuilder.CreateHorizontalBarChart(
            "Storage per platform (GB, top 12)",
            snapshot.PlatformStats
                .Where(item => item.TotalBytes > 0)
                .OrderByDescending(item => item.TotalBytes)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .Take(12)
                .Select(item => (item.Name, item.TotalBytes / 1_073_741_824.0))
                .ToList(),
            "GB",
            maxItems: 12,
            valueLabelFormat: "{0:0.#}");

        ExtensionChart = StatisticsChartBuilder.CreatePieChart(
            "Files by extension",
            snapshot.ExtensionBreakdown
                .Select(item => (item.Label, (double)item.Count))
                .ToList());

        ContainerTypeChart = StatisticsChartBuilder.CreatePieChart(
            "Files by container type",
            snapshot.ContainerTypeBreakdown
                .Select(item => (item.Label, (double)item.Count))
                .ToList());

        FileStatusChart = StatisticsChartBuilder.CreatePieChart(
            "Files by status",
            snapshot.FileStatusBreakdown
                .Select(item => (item.Label, (double)item.Count))
                .ToList());

        DuplicateKindChart = StatisticsChartBuilder.CreateHorizontalBarChart(
            "Duplicates by kind",
            [
                ("Container hash", snapshot.DuplicateSummary.ContainerHashCount),
                ("Inner hash", snapshot.DuplicateSummary.InnerHashCount),
                ("Similar title", snapshot.DuplicateSummary.SimilarFilenameCount)
            ],
            "Files",
            maxItems: 3);

        var platformDuplicates = snapshot.PlatformDuplicateSummaries.Take(10).ToList();
        PlatformDuplicatesChart = StatisticsChartBuilder.CreateStackedBarChart(
            "Duplicates by platform (top 10)",
            platformDuplicates.Select(item => item.PlatformName).ToList(),
            [
                (
                    "Container",
                    platformDuplicates.Select(item => (double)item.ContainerHashCount).ToList(),
                    StatisticsChartBuilder.DuplicateContainerColor),
                (
                    "Inner",
                    platformDuplicates.Select(item => (double)item.InnerHashCount).ToList(),
                    StatisticsChartBuilder.DuplicateInnerColor),
                (
                    "Similar",
                    platformDuplicates.Select(item => (double)item.SimilarFilenameCount).ToList(),
                    StatisticsChartBuilder.DuplicateSimilarColor)
            ]);

        StorageBreakdownChart = StatisticsChartBuilder.CreateStorageComparisonChart(
            "Storage vs deduplication savings",
            snapshot.Storage.EffectiveUniqueBytes,
            snapshot.Storage.ContainerDuplicateWastedBytes,
            snapshot.Storage.InnerDuplicateWastedBytes);

        RomSetCoverageChart = StatisticsChartBuilder.CreateHorizontalBarChart(
            "ROM set coverage",
            [
                ("In ROM sets", snapshot.RomSetCoverage.FilesInSets),
                ("Standalone", snapshot.RomSetCoverage.StandaloneFiles)
            ],
            "Files",
            maxItems: 2);
    }
}

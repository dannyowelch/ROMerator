using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ROMerator.Core.Options;

namespace ROMerator.Desktop.ViewModels;

public partial class GlobalOptionsViewModel : ObservableObject
{
    private readonly GlobalOptionsService _globalOptionsService;
    private readonly GlobalOptions _originalOptions;

    public GlobalOptionsViewModel(GlobalOptionsService globalOptionsService)
    {
        _globalOptionsService = globalOptionsService;
        _originalOptions = GlobalOptionsService.Normalize(globalOptionsService.GetOptions());

        SkipHashForLargeFiles = _originalOptions.SkipHashForLargeFiles;
        LargeFileThresholdGb = BytesToGigabytes(_originalOptions.LargeFileHashThresholdBytes).ToString("0.##");
        SkipHashForExtensions = _originalOptions.SkipHashForExtensions;
        SkipHashExtensionsText = _originalOptions.SkipHashExtensions;
        SkipHashForArchiveContainers = _originalOptions.SkipHashForArchiveContainers;
        ScanParallelismText = FormatScanParallelism(_originalOptions.ScanParallelism);
        UseSystemInfoScanExtensions = _originalOptions.UseSystemInfoScanExtensions;
    }

    public bool Saved { get; private set; }

    [ObservableProperty]
    private bool _skipHashForLargeFiles = true;

    [ObservableProperty]
    private string _largeFileThresholdGb = "5";

    [ObservableProperty]
    private bool _skipHashForExtensions = true;

    [ObservableProperty]
    private string _skipHashExtensionsText = GlobalOptions.DefaultSkipHashExtensions;

    [ObservableProperty]
    private bool _skipHashForArchiveContainers = true;

    [ObservableProperty]
    private string _scanParallelismText = "0";

    [ObservableProperty]
    private bool _useSystemInfoScanExtensions;

    public string LargeFileThresholdHint =>
        SkipHashForLargeFiles
            ? "Files larger than this size will not be hashed during scans."
            : "All files will be hashed during scans, regardless of size.";

    public string SkipHashExtensionsHint =>
        SkipHashForExtensions
            ? "Comma-separated extensions without dots. Matching loose files will not be hashed during scans."
            : "All file extensions will be hashed during scans.";

    public string SkipHashForArchiveContainersHint =>
        SkipHashForArchiveContainers
            ? "Archive wrapper files are not hashed; inner ROM entries are still hashed when allowed."
            : "Archive container files are hashed in addition to their inner ROM entries.";

    public string ScanParallelismHint =>
        "Number of files processed concurrently during scans. Use 0 for automatic (half of logical CPU count, typically one file per physical core). Increase manually for faster scans on fast storage.";

    public string UseSystemInfoScanExtensionsHint =>
        UseSystemInfoScanExtensions
            ? "Scan extension lists may be overridden by systeminfo.txt files in mapped ROM folders."
            : "Scan extensions come from the ES-DE catalog or saved platform settings only.";

    partial void OnSkipHashForLargeFilesChanged(bool value) =>
        OnPropertyChanged(nameof(LargeFileThresholdHint));

    partial void OnSkipHashForExtensionsChanged(bool value) =>
        OnPropertyChanged(nameof(SkipHashExtensionsHint));

    partial void OnSkipHashForArchiveContainersChanged(bool value) =>
        OnPropertyChanged(nameof(SkipHashForArchiveContainersHint));

    partial void OnUseSystemInfoScanExtensionsChanged(bool value) =>
        OnPropertyChanged(nameof(UseSystemInfoScanExtensionsHint));

    [RelayCommand]
    private void Save()
    {
        if (!TryParseThresholdGb(LargeFileThresholdGb, out var thresholdGb)
            || !TryParseScanParallelism(ScanParallelismText, out var scanParallelism))
        {
            return;
        }

        var options = new GlobalOptions
        {
            SkipHashForLargeFiles = SkipHashForLargeFiles,
            LargeFileHashThresholdBytes = GigabytesToBytes(thresholdGb),
            SkipHashForExtensions = SkipHashForExtensions,
            SkipHashExtensions = SkipHashExtensionsText,
            SkipHashForArchiveContainers = SkipHashForArchiveContainers,
            ScanParallelism = scanParallelism,
            UseSystemInfoScanExtensions = UseSystemInfoScanExtensions
        };

        _globalOptionsService.SaveOptions(options);
        Saved = true;
    }

    public bool TryValidate(out string? errorMessage)
    {
        if (!TryParseThresholdGb(LargeFileThresholdGb, out _))
        {
            errorMessage = "Enter a large-file threshold between 0.1 and 1024 GB.";
            return false;
        }

        if (!TryParseScanParallelism(ScanParallelismText, out _))
        {
            errorMessage = $"Enter scan parallelism between 0 and {GlobalOptions.MaxScanParallelism}, or 0 for automatic.";
            return false;
        }

        if (SkipHashForExtensions && SkipHashExtensionsParser.Parse(SkipHashExtensionsText).Count == 0)
        {
            errorMessage = "Enter at least one extension to skip, or turn off skip hash for extensions.";
            return false;
        }

        errorMessage = null;
        return true;
    }

    private static bool TryParseThresholdGb(string text, out double gigabytes)
    {
        gigabytes = 0;
        if (!double.TryParse(text.Trim(), out gigabytes))
        {
            return false;
        }

        return gigabytes is >= 0.1 and <= 1024;
    }

    private static bool TryParseScanParallelism(string text, out int scanParallelism)
    {
        scanParallelism = 0;
        if (!int.TryParse(text.Trim(), out scanParallelism))
        {
            return false;
        }

        return scanParallelism is >= 0 and <= GlobalOptions.MaxScanParallelism;
    }

    private static string FormatScanParallelism(int scanParallelism) =>
        scanParallelism.ToString();

    private static double BytesToGigabytes(long bytes) =>
        bytes / (1024d * 1024 * 1024);

    private static long GigabytesToBytes(double gigabytes) =>
        (long)Math.Round(gigabytes * 1024 * 1024 * 1024);
}

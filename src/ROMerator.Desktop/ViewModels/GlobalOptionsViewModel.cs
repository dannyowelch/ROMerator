using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ROMerator.Core.Options;
using ROMerator.Desktop.Services;

namespace ROMerator.Desktop.ViewModels;

public partial class GlobalOptionsViewModel : ObservableObject
{
    private readonly GlobalOptionsService _globalOptionsService;
    private readonly IPlatformPrimaryCollectionsEditorLauncher _platformPrimaryCollectionsEditorLauncher;
    private readonly Action? _onPrimaryCollectionsUpdated;
    private readonly GlobalOptions _originalOptions;

    public GlobalOptionsViewModel(
        GlobalOptionsService globalOptionsService,
        IPlatformPrimaryCollectionsEditorLauncher platformPrimaryCollectionsEditorLauncher,
        Action? onPrimaryCollectionsUpdated = null)
    {
        _globalOptionsService = globalOptionsService;
        _platformPrimaryCollectionsEditorLauncher = platformPrimaryCollectionsEditorLauncher;
        _onPrimaryCollectionsUpdated = onPrimaryCollectionsUpdated;
        _originalOptions = GlobalOptionsService.Normalize(globalOptionsService.GetOptions());

        SkipHashForLargeFiles = _originalOptions.SkipHashForLargeFiles;
        LargeFileThresholdGb = BytesToGigabytes(_originalOptions.LargeFileHashThresholdBytes).ToString("0.##");
        SkipHashForExtensions = _originalOptions.SkipHashForExtensions;
        SkipHashExtensionsText = _originalOptions.SkipHashExtensions;
        SkipHashForArchiveContainers = _originalOptions.SkipHashForArchiveContainers;
        ScanParallelismAutomatic = _originalOptions.ScanParallelism <= 0;
        _manualScanParallelism = _originalOptions.ScanParallelism > 0
            ? _originalOptions.ScanParallelism
            : GlobalOptions.ResolveAutomaticScanParallelism();
        ScanParallelismText = FormatScanParallelismDisplay(ScanParallelismAutomatic, _manualScanParallelism);
        UseSystemInfoScanExtensions = _originalOptions.UseSystemInfoScanExtensions;
    }

    public bool Saved { get; private set; }

    [ObservableProperty]
    private bool _skipHashForLargeFiles = true;

    [ObservableProperty]
    private string _largeFileThresholdGb = "4";

    [ObservableProperty]
    private bool _skipHashForExtensions = true;

    [ObservableProperty]
    private string _skipHashExtensionsText = GlobalOptions.DefaultSkipHashExtensions;

    [ObservableProperty]
    private bool _skipHashForArchiveContainers;

    [ObservableProperty]
    private string _scanParallelismText = "0";

    [ObservableProperty]
    private bool _scanParallelismAutomatic = true;

    [ObservableProperty]
    private bool _useSystemInfoScanExtensions;

    private int _manualScanParallelism = GlobalOptions.ResolveAutomaticScanParallelism();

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
        ScanParallelismAutomatic
            ? "Number of files processed concurrently during scans. Automatic uses half of logical CPU count (typically one file per physical core)."
            : "Number of files processed concurrently during scans. Increase for faster scans on fast storage.";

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

    partial void OnScanParallelismAutomaticChanged(bool value)
    {
        if (value)
        {
            if (TryParseManualScanParallelism(ScanParallelismText, out var manual))
            {
                _manualScanParallelism = manual;
            }

            ScanParallelismText = GlobalOptions.ResolveAutomaticScanParallelism().ToString();
        }
        else
        {
            ScanParallelismText = _manualScanParallelism.ToString();
        }

        OnPropertyChanged(nameof(ScanParallelismHint));
    }

    [RelayCommand]
    private void EditPlatformPrimaryCollections()
    {
        if (_platformPrimaryCollectionsEditorLauncher.Launch(Application.Current.MainWindow))
        {
            _onPrimaryCollectionsUpdated?.Invoke();
        }
    }

    [RelayCommand]
    private void Save()
    {
        if (!TryParseThresholdGb(LargeFileThresholdGb, out var thresholdGb)
            || !TryResolveScanParallelismForSave(out var scanParallelism))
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

        if (!TryResolveScanParallelismForSave(out _))
        {
            errorMessage = ScanParallelismAutomatic
                ? "Unable to resolve automatic scan parallelism."
                : $"Enter scan parallelism between 1 and {GlobalOptions.MaxScanParallelism}.";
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

    private bool TryResolveScanParallelismForSave(out int scanParallelism)
    {
        if (ScanParallelismAutomatic)
        {
            scanParallelism = GlobalOptions.DefaultScanParallelism;
            return true;
        }

        if (!TryParseManualScanParallelism(ScanParallelismText, out scanParallelism))
        {
            return false;
        }

        _manualScanParallelism = scanParallelism;
        return true;
    }

    private static bool TryParseManualScanParallelism(string text, out int scanParallelism)
    {
        scanParallelism = 0;
        if (!int.TryParse(text.Trim(), out scanParallelism))
        {
            return false;
        }

        return scanParallelism is >= 1 and <= GlobalOptions.MaxScanParallelism;
    }

    private static string FormatScanParallelismDisplay(bool automatic, int manualValue) =>
        automatic
            ? GlobalOptions.ResolveAutomaticScanParallelism().ToString()
            : manualValue.ToString();

    private static double BytesToGigabytes(long bytes) =>
        bytes / (1024d * 1024 * 1024);

    private static long GigabytesToBytes(double gigabytes) =>
        (long)Math.Round(gigabytes * 1024 * 1024 * 1024);
}

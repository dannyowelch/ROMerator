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

    public string LargeFileThresholdHint =>
        SkipHashForLargeFiles
            ? "Files larger than this size will not be hashed during scans."
            : "All files will be hashed during scans, regardless of size.";

    public string SkipHashExtensionsHint =>
        SkipHashForExtensions
            ? "Comma-separated extensions without dots. Matching files will not be hashed during scans."
            : "All file extensions will be hashed during scans.";

    partial void OnSkipHashForLargeFilesChanged(bool value) =>
        OnPropertyChanged(nameof(LargeFileThresholdHint));

    partial void OnSkipHashForExtensionsChanged(bool value) =>
        OnPropertyChanged(nameof(SkipHashExtensionsHint));

    [RelayCommand]
    private void Save()
    {
        if (!TryParseThresholdGb(LargeFileThresholdGb, out var thresholdGb))
        {
            return;
        }

        var options = new GlobalOptions
        {
            SkipHashForLargeFiles = SkipHashForLargeFiles,
            LargeFileHashThresholdBytes = GigabytesToBytes(thresholdGb),
            SkipHashForExtensions = SkipHashForExtensions,
            SkipHashExtensions = SkipHashExtensionsText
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

    private static double BytesToGigabytes(long bytes) =>
        bytes / (1024d * 1024 * 1024);

    private static long GigabytesToBytes(double gigabytes) =>
        (long)Math.Round(gigabytes * 1024 * 1024 * 1024);
}

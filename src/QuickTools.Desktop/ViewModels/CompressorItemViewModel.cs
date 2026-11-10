using System.IO;
using System.Windows;
using System.Windows.Media;
using QuickTools.Desktop.Common;

namespace QuickTools.Desktop.ViewModels;

/// <summary>
/// Observable ViewModel representing a single file item in the compressor list.
/// </summary>
public class CompressorItemViewModel : ObservableObject
{
    private string _filePath;
    private long _originalSizeBytes;
    private long _compressedSizeBytes;
    private string _originalSizeFormatted = "-";
    private string _resultSizeFormatted = "-";
    private string _savedPercentFormatted = "-";
    private string _statusText = "Pending";
    private Brush _statusBrush = Brushes.Gray;
    private double _progress;
    private bool _showProgressBar;

    public string FilePath
    {
        get => _filePath;
        set
        {
            if (SetProperty(ref _filePath, value))
            {
                OnPropertyChanged(nameof(FileName));
            }
        }
    }

    public string FileName => Path.GetFileName(_filePath);

    public long OriginalSizeBytes
    {
        get => _originalSizeBytes;
        set
        {
            if (SetProperty(ref _originalSizeBytes, value))
            {
                OriginalSizeFormatted = FormatSize(value);
            }
        }
    }

    public long CompressedSizeBytes
    {
        get => _compressedSizeBytes;
        set
        {
            if (SetProperty(ref _compressedSizeBytes, value))
            {
                ResultSizeFormatted = FormatSize(value);
            }
        }
    }

    public string OriginalSizeFormatted
    {
        get => _originalSizeFormatted;
        set => SetProperty(ref _originalSizeFormatted, value);
    }

    public string ResultSizeFormatted
    {
        get => _resultSizeFormatted;
        set => SetProperty(ref _resultSizeFormatted, value);
    }

    public string SavedPercentFormatted
    {
        get => _savedPercentFormatted;
        set => SetProperty(ref _savedPercentFormatted, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public Brush StatusBrush
    {
        get => _statusBrush;
        set => SetProperty(ref _statusBrush, value);
    }

    public double Progress
    {
        get => _progress;
        set => SetProperty(ref _progress, value);
    }

    public bool ShowProgressBar
    {
        get => _showProgressBar;
        set
        {
            if (SetProperty(ref _showProgressBar, value))
            {
                OnPropertyChanged(nameof(StatusVisibility));
                OnPropertyChanged(nameof(ProgressVisibility));
            }
        }
    }

    public Visibility StatusVisibility => ShowProgressBar ? Visibility.Collapsed : Visibility.Visible;
    public Visibility ProgressVisibility => ShowProgressBar ? Visibility.Visible : Visibility.Collapsed;

    public CompressorItemViewModel(string filePath)
    {
        _filePath = filePath;
        try
        {
            if (File.Exists(filePath))
            {
                var fi = new FileInfo(filePath);
                OriginalSizeBytes = fi.Length;
            }
        }
        catch
        {
            OriginalSizeFormatted = "Unknown";
        }
    }

    public static string FormatSize(long bytes)
    {
        double len = bytes;
        return len > 1024 * 1024
            ? $"{(len / (1024 * 1024)).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)} MB"
            : $"{(len / 1024):F0} KB";
    }
}

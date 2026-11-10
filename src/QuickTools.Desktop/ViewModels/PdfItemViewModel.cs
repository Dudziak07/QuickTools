using System.IO;
using QuickTools.Desktop.Common;

namespace QuickTools.Desktop.ViewModels;

/// <summary>
/// Observable ViewModel representing a single PDF or image item in PDF tools collections.
/// </summary>
public class PdfItemViewModel : ObservableObject
{
    private string _filePath;
    private long _sizeBytes;
    private string _sizeFormatted = "Unknown";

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

    public long SizeBytes
    {
        get => _sizeBytes;
        set
        {
            if (SetProperty(ref _sizeBytes, value))
            {
                SizeFormatted = FormatSize(value);
            }
        }
    }

    public string SizeFormatted
    {
        get => _sizeFormatted;
        set => SetProperty(ref _sizeFormatted, value);
    }

    public PdfItemViewModel(string filePath)
    {
        _filePath = filePath;
        try
        {
            if (File.Exists(filePath))
            {
                var fi = new FileInfo(filePath);
                SizeBytes = fi.Length;
            }
        }
        catch
        {
            SizeFormatted = "Unknown";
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

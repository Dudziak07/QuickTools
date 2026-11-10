using System.IO;
using System.Windows.Media;
using QuickTools.Desktop.Common;

namespace QuickTools.Desktop.ViewModels;

/// <summary>
/// Observable ViewModel representing a single file item in the image converter list.
/// </summary>
public class ImageConverterItemViewModel : ObservableObject
{
    private string _filePath;
    private string _statusText = "Pending";
    private Brush _statusBrush = Brushes.Gray;
    private double _progress;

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

    public ImageConverterItemViewModel(string filePath)
    {
        _filePath = filePath;
    }
}

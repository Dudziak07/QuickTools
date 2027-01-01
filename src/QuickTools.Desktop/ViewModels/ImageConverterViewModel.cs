using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using ImageMagick;
using Microsoft.Win32;
using QuickTools.Core.Abstractions;
using QuickTools.Desktop.Common;

namespace QuickTools.Desktop.ViewModels;

/// <summary>
/// ViewModel managing bulk image conversion workflows.
/// </summary>
public class ImageConverterViewModel : ObservableObject
{
    private readonly IImageService _imageService;

    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".heic", ".bmp", ".tiff", ".tif", ".gif", ".ico", ".tga"
    };

    private string _selectedFormat = "JPG";
    private bool _saveToSourceDir = true;
    private bool _saveToCustomDir;
    private string? _customDestDir;
    private double _overallProgress;
    private string _overallText = ThemeAndLocaleManager.GetString("OverallIdle", "Ready");
    private bool _isProcessing;
    private bool _hasErrors;
    private string? _errorLogPath;
    private CancellationTokenSource? _cts;

    public ObservableCollection<ImageConverterItemViewModel> Files { get; } = new();

    public string SelectedFormat
    {
        get => _selectedFormat;
        set => SetProperty(ref _selectedFormat, value);
    }

    public bool SaveToSourceDir
    {
        get => _saveToSourceDir;
        set
        {
            if (SetProperty(ref _saveToSourceDir, value))
            {
                if (value) SaveToCustomDir = false;
                OnPropertyChanged(nameof(DisplayDestDir));
                OnPropertyChanged(nameof(CanBrowseFolder));
            }
        }
    }

    public bool SaveToCustomDir
    {
        get => _saveToCustomDir;
        set
        {
            if (SetProperty(ref _saveToCustomDir, value))
            {
                if (value) SaveToSourceDir = false;
                OnPropertyChanged(nameof(DisplayDestDir));
                OnPropertyChanged(nameof(CanBrowseFolder));
            }
        }
    }

    public string? CustomDestDir
    {
        get => _customDestDir;
        set
        {
            if (SetProperty(ref _customDestDir, value))
            {
                OnPropertyChanged(nameof(DisplayDestDir));
            }
        }
    }

    public string DisplayDestDir => SaveToSourceDir
        ? ThemeAndLocaleManager.GetString("SaveSource", "Save in source directory")
        : (_customDestDir ?? ThemeAndLocaleManager.DefaultOutputDir);

    public bool CanBrowseFolder => SaveToCustomDir && !_isProcessing;

    public double OverallProgress
    {
        get => _overallProgress;
        set => SetProperty(ref _overallProgress, value);
    }

    public string OverallText
    {
        get => _overallText;
        set => SetProperty(ref _overallText, value);
    }

    public bool IsProcessing
    {
        get => _isProcessing;
        set
        {
            if (SetProperty(ref _isProcessing, value))
            {
                OnPropertyChanged(nameof(CanModify));
                OnPropertyChanged(nameof(CanBrowseFolder));
                OnPropertyChanged(nameof(ProcessingVisibility));
                OnPropertyChanged(nameof(IdleVisibility));
                ConvertCommand.RaiseCanExecuteChanged();
                CancelCommand.RaiseCanExecuteChanged();
                AddFilesCommand.RaiseCanExecuteChanged();
                AddFolderCommand.RaiseCanExecuteChanged();
                ClearCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasErrors
    {
        get => _hasErrors;
        set
        {
            if (SetProperty(ref _hasErrors, value))
            {
                OnPropertyChanged(nameof(LogVisibility));
            }
        }
    }

    public string FilesCountText => string.Format(ThemeAndLocaleManager.GetString("SelectedCount", "Files selected: {0}"), Files.Count);
    public bool HasFiles => Files.Count > 0;
    public bool CanModify => !_isProcessing;
    public Visibility ProcessingVisibility => _isProcessing ? Visibility.Visible : Visibility.Collapsed;
    public Visibility IdleVisibility => _isProcessing ? Visibility.Collapsed : Visibility.Visible;
    public Visibility WatermarkVisibility => HasFiles ? Visibility.Collapsed : Visibility.Visible;
    public Visibility LogVisibility => _hasErrors ? Visibility.Visible : Visibility.Collapsed;

    public RelayCommand AddFilesCommand { get; }
    public RelayCommand AddFolderCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand BrowseFolderCommand { get; }
    public AsyncRelayCommand ConvertCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand OpenLogCommand { get; }

    public ImageConverterViewModel(IImageService imageService)
    {
        _imageService = imageService ?? throw new ArgumentNullException(nameof(imageService));
        ThemeAndLocaleManager.ResourceChanged += () =>
        {
            OnPropertyChanged(nameof(DisplayDestDir));
            OnPropertyChanged(nameof(FilesCountText));
            if (!_isProcessing && Files.Count == 0)
            {
                OverallText = ThemeAndLocaleManager.GetString("OverallIdle", "Ready");
            }
        };

        AddFilesCommand = new RelayCommand(AddFiles, () => !_isProcessing);
        AddFolderCommand = new RelayCommand(AddFolder, () => !_isProcessing);
        ClearCommand = new RelayCommand(ClearFiles, () => !_isProcessing && Files.Count > 0);
        BrowseFolderCommand = new RelayCommand(BrowseFolder, () => CanBrowseFolder);
        ConvertCommand = new AsyncRelayCommand(ConvertAsync, () => !_isProcessing && Files.Count > 0);
        CancelCommand = new RelayCommand(CancelConversion, () => _isProcessing);
        OpenLogCommand = new RelayCommand(OpenLog, () => _hasErrors && !string.IsNullOrEmpty(_errorLogPath));

        Files.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasFiles));
            OnPropertyChanged(nameof(FilesCountText));
            OnPropertyChanged(nameof(WatermarkVisibility));
            ClearCommand.RaiseCanExecuteChanged();
            ConvertCommand.RaiseCanExecuteChanged();
        };
    }

    public void AddFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        if (Files.Any(f => f.FilePath.Equals(path, StringComparison.OrdinalIgnoreCase))) return;
        Files.Add(new ImageConverterItemViewModel(path));
    }

    public void AddFiles()
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "Image Files|*.jpg;*.jpeg;*.png;*.webp;*.heic;*.bmp;*.tiff;*.tif;*.gif;*.ico;*.tga"
        };
        if (dlg.ShowDialog() == true)
        {
            foreach (var file in dlg.FileNames) AddFile(file);
        }
    }

    public void AddFolder()
    {
        var dlg = new OpenFolderDialog { Title = "Select Source Folder" };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                var files = Directory.GetFiles(dlg.FolderName, "*.*", SearchOption.AllDirectories)
                    .Where(f => SupportedExtensions.Contains(Path.GetExtension(f)));
                foreach (var file in files) AddFile(file);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to read folder: {ex.Message}", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    public void ClearFiles()
    {
        Files.Clear();
        OverallProgress = 0;
        OverallText = ThemeAndLocaleManager.GetString("OverallIdle", "Ready");
        HasErrors = false;
        _errorLogPath = null;
    }

    public void BrowseFolder()
    {
        var dlg = new OpenFolderDialog { Title = "Select Destination Directory" };
        if (dlg.ShowDialog() == true)
        {
            CustomDestDir = dlg.FolderName;
        }
    }

    public void CancelConversion()
    {
        if (_cts != null && !_cts.IsCancellationRequested)
        {
            _cts.Cancel();
        }
    }

    public void OpenLog()
    {
        if (!string.IsNullOrEmpty(_errorLogPath) && File.Exists(_errorLogPath))
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = _errorLogPath, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to open log file: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    public async Task ConvertAsync()
    {
        if (Files.Count == 0) return;

        string destinationDir = SaveToSourceDir
            ? (Path.GetDirectoryName(Files[0].FilePath) ?? ThemeAndLocaleManager.DefaultOutputDir)
            : (_customDestDir ?? ThemeAndLocaleManager.DefaultOutputDir);

        IsProcessing = true;
        HasErrors = false;
        _errorLogPath = null;
        _cts = new CancellationTokenSource();

        var errors = new ConcurrentBag<(string File, string Error)>();
        int total = Files.Count;
        int completed = 0;

        OverallProgress = 0;
        OverallText = $"Overall Progress: 0% (0/{total})";

        foreach (var item in Files)
        {
            item.StatusText = "Pending";
            item.StatusBrush = Brushes.Gray;
            item.Progress = 0;
        }

        var targetFormat = SelectedFormat switch
        {
            "JPG" => MagickFormat.Jpg,
            "PNG" => MagickFormat.Png,
            "WebP" => MagickFormat.WebP,
            "HEIC" => MagickFormat.Heic,
            "BMP" => MagickFormat.Bmp,
            "GIF" => MagickFormat.Gif,
            "TIFF" => MagickFormat.Tiff,
            "ICO" => MagickFormat.Ico,
            "PDF" => MagickFormat.Pdf,
            _ => MagickFormat.Jpg
        };

        bool wasCancelled = false;

        try
        {
            var fileMap = Files.ToDictionary(f => f.FilePath, f => f, StringComparer.OrdinalIgnoreCase);

            Func<string, Task> onFileStart = filePath =>
            {
                Application.Current.Dispatcher.BeginInvoke(() =>
                {
                    if (fileMap.TryGetValue(filePath, out var item))
                    {
                        item.StatusText = "Processing";
                        item.StatusBrush = new SolidColorBrush(Color.FromRgb(245, 158, 11)); // Amber
                    }
                });
                return Task.CompletedTask;
            };

            Action<string, int> onFileProgress = (filePath, percent) =>
            {
                Application.Current.Dispatcher.BeginInvoke(() =>
                {
                    if (fileMap.TryGetValue(filePath, out var item))
                    {
                        item.Progress = percent;
                    }
                });
            };

            Func<string, Task> onFileComplete = filePath =>
            {
                Application.Current.Dispatcher.BeginInvoke(() =>
                {
                    if (fileMap.TryGetValue(filePath, out var item))
                    {
                        item.StatusText = "Completed";
                        item.StatusBrush = new SolidColorBrush(Color.FromRgb(16, 185, 129)); // Green
                        item.Progress = 100;
                    }

                    int done = Interlocked.Increment(ref completed);
                    double pct = (done / (double)total) * 100.0;
                    OverallProgress = pct;
                    OverallText = $"Overall Progress: {pct:F0}% ({done}/{total})";
                });
                return Task.CompletedTask;
            };

            Action<string, Exception> onFileError = (filePath, ex) =>
            {
                errors.Add((filePath, ex.Message));
                Application.Current.Dispatcher.BeginInvoke(() =>
                {
                    if (fileMap.TryGetValue(filePath, out var item))
                    {
                        item.StatusText = "Failed";
                        item.StatusBrush = new SolidColorBrush(Color.FromRgb(239, 68, 68)); // Red
                    }

                    int done = Interlocked.Increment(ref completed);
                    double pct = (done / (double)total) * 100.0;
                    OverallProgress = pct;
                    OverallText = $"Overall Progress: {pct:F0}% ({done}/{total})";
                });
            };

            var paths = Files.Select(f => f.FilePath).ToList();

            await _imageService.ConvertBatchAsync(
                paths,
                destinationDir,
                targetFormat,
                onFileStart,
                onFileProgress,
                onFileComplete,
                onFileError,
                _cts.Token);
        }
        catch (OperationCanceledException)
        {
            wasCancelled = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Unexpected error during batch conversion: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
            IsProcessing = false;
        }

        if (wasCancelled)
        {
            OverallText = "Conversion cancelled.";
            MessageBox.Show("Operation was cancelled by user.", "Cancelled", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (errors.Count > 0)
        {
            try
            {
                _errorLogPath = Path.Combine(Path.GetTempPath(), $"QuickTools_ConvertErrors_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
                File.WriteAllLines(_errorLogPath, errors.Select(e => $"[{Path.GetFileName(e.File)}] {e.Error}"));
                HasErrors = true;
            }
            catch { }

            MessageBox.Show($"Completed with {errors.Count} error(s).", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        else
        {
            MessageBox.Show("All images converted successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Models;
using QuickTools.Desktop.Common;

namespace QuickTools.Desktop.ViewModels;

/// <summary>
/// ViewModel orchestrating file compression batch workflows.
/// </summary>
public class CompressorViewModel : ObservableObject
{
    private readonly IFileCompressionService _compressionService;
    private readonly IVideoService _videoService;

    private static readonly HashSet<string> SupportedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".bmp", ".tiff", ".tif", ".gif", ".ico", ".tga", ".heic"
    };

    private static readonly HashSet<string> SupportedOfficeExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".docx", ".xlsx", ".pptx"
    };

    private static readonly HashSet<string> SupportedCodeExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".html", ".css", ".js", ".json", ".xml"
    };

    private static readonly HashSet<string> SupportedSvgExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".svg"
    };

    private static readonly HashSet<string> SupportedVideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4"
    };

    private CompressorItemViewModel? _selectedFile;
    private bool _stripMetadata = true;
    private int _compressionRatio = 50;
    private string _selectedPreset = "Custom";
    private bool _applyingPreset;
    private string _destinationDir = string.Empty;
    private double _overallProgress;
    private string _overallText = ThemeAndLocaleManager.GetString("OverallIdle", "Ready");
    private bool _isProcessing;
    private CancellationTokenSource? _cts;

    public ObservableCollection<CompressorItemViewModel> Files { get; } = new();

    public CompressorItemViewModel? SelectedFile
    {
        get => _selectedFile;
        set
        {
            if (SetProperty(ref _selectedFile, value))
            {
                RemoveSelectedCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool StripMetadata
    {
        get => _stripMetadata;
        set => SetProperty(ref _stripMetadata, value);
    }

    public int CompressionRatio
    {
        get => _compressionRatio;
        set
        {
            if (SetProperty(ref _compressionRatio, value) && !_applyingPreset)
            {
                _selectedPreset = "Custom";
                OnPropertyChanged(nameof(SelectedPreset));
            }
        }
    }

    public string SelectedPreset
    {
        get => _selectedPreset;
        set
        {
            if (!SetProperty(ref _selectedPreset, value)) return;
            ApplyPreset(value);
        }
    }

    private void ApplyPreset(string presetKey)
    {
        if (presetKey == "Custom") return;
        _applyingPreset = true;
        try
        {
            switch (presetKey)
            {
                case "Archive":
                    CompressionRatio = 10;
                    StripMetadata = false;
                    break;
                case "Balanced":
                    CompressionRatio = 65;
                    StripMetadata = true;
                    break;
                case "Maximum":
                    CompressionRatio = 85;
                    StripMetadata = true;
                    break;
            }
        }
        finally
        {
            _applyingPreset = false;
        }
    }

    public string DestinationDir
    {
        get => _destinationDir;
        set => SetProperty(ref _destinationDir, value);
    }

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
                OnPropertyChanged(nameof(ProcessingVisibility));
                OnPropertyChanged(nameof(IdleVisibility));
                OnPropertyChanged(nameof(CanModifyFiles));
                CompressCommand.RaiseCanExecuteChanged();
                CancelCommand.RaiseCanExecuteChanged();
                AddFilesCommand.RaiseCanExecuteChanged();
                AddFolderCommand.RaiseCanExecuteChanged();
                ClearCommand.RaiseCanExecuteChanged();
                RemoveSelectedCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasFiles => Files.Count > 0;
    public bool CanModifyFiles => !_isProcessing;
    public Visibility ProcessingVisibility => _isProcessing ? Visibility.Visible : Visibility.Collapsed;
    public Visibility IdleVisibility => _isProcessing ? Visibility.Collapsed : Visibility.Visible;
    public Visibility WatermarkVisibility => HasFiles ? Visibility.Collapsed : Visibility.Visible;

    public RelayCommand AddFilesCommand { get; }
    public RelayCommand AddFolderCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand RemoveSelectedCommand { get; }
    public RelayCommand BrowseDestCommand { get; }
    public AsyncRelayCommand CompressCommand { get; }
    public RelayCommand CancelCommand { get; }

    public CompressorViewModel(IFileCompressionService compressionService, IVideoService videoService)
    {
        _compressionService = compressionService ?? throw new ArgumentNullException(nameof(compressionService));
        _videoService = videoService ?? throw new ArgumentNullException(nameof(videoService));

        DestinationDir = ThemeAndLocaleManager.DefaultOutputDir;
        ThemeAndLocaleManager.ResourceChanged += () =>
        {
            if (!_isProcessing && Files.Count == 0)
            {
                OverallText = ThemeAndLocaleManager.GetString("OverallIdle", "Ready");
            }
        };

        AddFilesCommand = new RelayCommand(AddFiles, () => !_isProcessing);
        AddFolderCommand = new RelayCommand(AddFolder, () => !_isProcessing);
        ClearCommand = new RelayCommand(ClearFiles, () => !_isProcessing && Files.Count > 0);
        RemoveSelectedCommand = new RelayCommand(RemoveSelected, () => !_isProcessing && SelectedFile != null);
        BrowseDestCommand = new RelayCommand(BrowseDest, () => !_isProcessing);
        CompressCommand = new AsyncRelayCommand(CompressAsync, () => !_isProcessing && Files.Count > 0);
        CancelCommand = new RelayCommand(CancelCompression, () => _isProcessing);

        Files.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasFiles));
            OnPropertyChanged(nameof(WatermarkVisibility));
            ClearCommand.RaiseCanExecuteChanged();
            CompressCommand.RaiseCanExecuteChanged();
        };
    }

    public void AddFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        if (Files.Any(f => f.FilePath.Equals(path, StringComparison.OrdinalIgnoreCase))) return;

        Files.Add(new CompressorItemViewModel(path));
    }

    public void AddFiles()
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "All Supported Files|*.pdf;*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.tiff;*.tif;*.gif;*.ico;*.tga;*.heic;*.docx;*.xlsx;*.pptx;*.svg;*.html;*.css;*.js;*.json;*.xml;*.mp4"
        };
        if (dlg.ShowDialog() == true)
        {
            foreach (var file in dlg.FileNames) AddFile(file);
        }
    }

    public void AddFolder()
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog() == true)
        {
            try
            {
                var files = Directory.GetFiles(dlg.FolderName, "*.*", SearchOption.AllDirectories)
                    .Where(f => f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ||
                                SupportedImageExtensions.Contains(Path.GetExtension(f)) ||
                                SupportedOfficeExtensions.Contains(Path.GetExtension(f)) ||
                                SupportedCodeExtensions.Contains(Path.GetExtension(f)) ||
                                SupportedSvgExtensions.Contains(Path.GetExtension(f)) ||
                                SupportedVideoExtensions.Contains(Path.GetExtension(f)));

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
        SelectedFile = null;
        OverallProgress = 0;
        OverallText = ThemeAndLocaleManager.GetString("OverallIdle", "Ready");
    }

    public void RemoveSelected()
    {
        if (SelectedFile != null)
        {
            Files.Remove(SelectedFile);
            SelectedFile = null;
        }
    }

    public void BrowseDest()
    {
        var dlg = new OpenFolderDialog
        {
            InitialDirectory = Directory.Exists(DestinationDir) ? DestinationDir : Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
        };
        if (dlg.ShowDialog() == true)
        {
            DestinationDir = dlg.FolderName;
        }
    }

    public void CancelCompression()
    {
        if (_cts != null && !_cts.IsCancellationRequested)
        {
            _cts.Cancel();
        }
    }

    public async Task CompressAsync()
    {
        if (Files.Count == 0)
        {
            MessageBox.Show("Please add files to compress.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(DestinationDir))
        {
            MessageBox.Show("Please select a destination path.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        bool hasVideos = Files.Any(f => f.FilePath.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase));
        if (hasVideos && !_videoService.IsAvailable())
        {
            MessageBox.Show(
                "FFmpeg is required for video compression. Please ensure ffmpeg is installed in PATH or placed in '%LOCALAPPDATA%\\QuickTools\\bin\\ffmpeg.exe'.",
                "Warning",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        IsProcessing = true;
        _cts = new CancellationTokenSource();

        int total = Files.Count;
        int completed = 0;
        var errors = new ConcurrentBag<(string File, string Error)>();

        OverallProgress = 0;
        OverallText = $"Overall Progress: 0% (0/{total})";

        foreach (var file in Files)
        {
            file.StatusText = "Compressing...";
            file.StatusBrush = new SolidColorBrush(Color.FromRgb(245, 158, 11)); // Amber
            file.ShowProgressBar = false;
        }

        bool wasCancelled = false;

        try
        {
            var options = new CompressionOptions
            {
                CompressionRatio = CompressionRatio,
                StripMetadata = StripMetadata
            };

            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = Environment.ProcessorCount,
                CancellationToken = _cts.Token
            };

            var items = Files.ToList();

            await Parallel.ForEachAsync(items, parallelOptions, async (item, ct) =>
            {
                long origSize = item.OriginalSizeBytes;
                try
                {
                    string fileName = Path.GetFileName(item.FilePath);
                    string destPath = Path.Combine(DestinationDir, fileName);
                    string ext = Path.GetExtension(item.FilePath);

                    if (ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                    {
                        destPath = Path.Combine(DestinationDir, $"{Path.GetFileNameWithoutExtension(item.FilePath)}_compressed.pdf");
                    }

                    IProgress<double>? progressReporter = ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase)
                        ? new Progress<double>(p =>
                        {
                            Application.Current.Dispatcher.Invoke(() =>
                            {
                                item.ShowProgressBar = true;
                                item.Progress = p;
                            });
                        })
                        : null;

                    var compResult = await _compressionService.CompressAsync(item.FilePath, destPath, options, progressReporter, ct);
                    long finalCompSize = compResult.CompressedSizeBytes;

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        item.ShowProgressBar = false;
                        item.CompressedSizeBytes = finalCompSize;

                        if (finalCompSize < origSize && origSize > 0)
                        {
                            double savedPct = (origSize - finalCompSize) * 100.0 / origSize;
                            item.SavedPercentFormatted = $"-{savedPct:F0}%";
                            item.StatusText = "Compressed";
                            item.StatusBrush = new SolidColorBrush(Color.FromRgb(16, 185, 129)); // Green
                        }
                        else
                        {
                            item.SavedPercentFormatted = "0%";
                            item.StatusText = "Optimized";
                            item.StatusBrush = Brushes.Gray;
                        }
                    });
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    errors.Add((item.FilePath, ex.Message));
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        item.ShowProgressBar = false;
                        item.StatusText = "Error";
                        item.StatusBrush = new SolidColorBrush(Color.FromRgb(239, 68, 68)); // Red
                    });
                }
                finally
                {
                    int done = Interlocked.Increment(ref completed);
                    double pct = (done / (double)total) * 100.0;
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        OverallProgress = pct;
                        OverallText = $"Overall Progress: {pct:F0}% ({done}/{total})";
                    });
                }
            });
        }
        catch (OperationCanceledException)
        {
            wasCancelled = true;
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
            IsProcessing = false;
        }

        if (wasCancelled)
        {
            OverallText = "Compression cancelled.";
            MessageBox.Show("Operation was cancelled by the user.", "Cancelled", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (errors.Count == 0)
        {
            OverallText = "Overall Progress: Complete (100%)";
            MessageBox.Show("All files compressed successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else
        {
            OverallText = $"Finished with {errors.Count} error(s).";
            MessageBox.Show($"Compression finished with {errors.Count} error(s).", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}

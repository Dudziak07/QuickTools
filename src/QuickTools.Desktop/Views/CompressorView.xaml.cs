using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Models;

namespace QuickTools.Desktop.Views;

/// <summary>
/// A graphical WPF UserControl providing a unified, single-screen interface for mixed lossless compression of images and PDFs.
/// </summary>
public partial class CompressorView : UserControl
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

    private readonly List<string> _files = new();
    private readonly Dictionary<string, CompressionRowState> _states = new();
    private bool _isProcessing;
    private CancellationTokenSource? _cts;

    private sealed class CompressionRowState
    {
        public Grid RowGrid { get; set; } = null!;
        public TextBlock ResultSizeText { get; set; } = null!;
        public TextBlock SavedPercentText { get; set; } = null!;
        public TextBlock StatusText { get; set; } = null!;
        public ProgressBar ProgressBar { get; set; } = null!;
    }

    public CompressorView()
    {
        InitializeComponent();

        _compressionService = App.Services.GetRequiredService<IFileCompressionService>();
        _videoService = App.Services.GetRequiredService<IVideoService>();

        StyleListBox(FileListBox);

        DestDirTxt.Text = ThemeAndLocaleManager.DefaultOutputDir;

        ThemeAndLocaleManager.ResourceChanged += RefreshLocalization;
        RefreshLocalization();
    }

    private void RefreshLocalization()
    {
        TitleText.Text = TryFindResource("CompTitle") as string ?? "FILE COMPRESSOR";
        SubtitleText.Text = TryFindResource("CompSubtitle") as string ?? "Lossless compression for images and PDF documents to reduce file size.";

        AddBtn.Content = TryFindResource("AddFiles") as string ?? "Add Files...";
        AddFolderBtn.Content = TryFindResource("AddFolder") as string ?? "Add Folder...";
        ClearBtn.Content = TryFindResource("ClearList") as string ?? "Clear List";

        if (!_isProcessing)
        {
            OverallText.Text = TryFindResource("ProgressIdle") as string ?? "Overall Progress: Idle";
        }

        if (string.IsNullOrWhiteSpace(DestDirTxt?.Text) || DestDirTxt.Text == Environment.GetFolderPath(Environment.SpecialFolder.Desktop))
        {
            if (DestDirTxt != null) DestDirTxt.Text = ThemeAndLocaleManager.DefaultOutputDir;
        }

        UpdateRatioLabelText();
        UpdateFileList();
    }

    private void UpdateFileList()
    {
        FileListBox.Items.Clear();
        foreach (var file in _files)
        {
            FileListBox.Items.Add(_states[file].RowGrid);
        }
        DragDropWatermark.Visibility = _files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string FormatSize(long bytes)
    {
        double len = bytes;
        return len > 1024 * 1024 ? $"{(len / (1024 * 1024)):F1} MB" : $"{(len / 1024):F0} KB";
    }

    private void OnAddFilesClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "All Supported Files|*.pdf;*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.tiff;*.tif;*.gif;*.ico;*.tga;*.heic;*.docx;*.xlsx;*.pptx;*.svg;*.html;*.css;*.js;*.json;*.xml;*.mp4"
        };
        if (dlg.ShowDialog() == true)
        {
            foreach (var file in dlg.FileNames) AddFile(file);
            UpdateFileList();
        }
    }

    private void OnAddFolderClicked(object sender, RoutedEventArgs e)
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
                UpdateFileList();
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(TryFindResource("MsgReadFolderError") as string ?? "Failed to read folder: {0}", ex.Message),
                    TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void AddFile(string path)
    {
        if (!_files.Contains(path))
        {
            _files.Add(path);
            _states[path] = CreateInitialRowState(path);
        }
    }

    private CompressionRowState CreateInitialRowState(string file)
    {
        var resultText = new TextBlock
        {
            Text = "-",
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Right,
            Opacity = 0.6
        };

        var ratioText = new TextBlock
        {
            Text = "-",
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Right,
            FontWeight = FontWeights.Bold
        };
        ratioText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");

        var statusText = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            FontSize = 10,
            FontWeight = FontWeights.Bold
        };
        statusText.SetResourceReference(TextBlock.TextProperty, "StatusCompressPending");
        statusText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");

        var pBar = new ProgressBar
        {
            Height = 10,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Visibility = Visibility.Collapsed
        };
        pBar.SetResourceReference(ProgressBar.BackgroundProperty, "InputBgBrush");
        pBar.SetResourceReference(ProgressBar.ForegroundProperty, "AccentBrush");
        pBar.SetResourceReference(ProgressBar.BorderBrushProperty, "BorderBrush");

        var state = new CompressionRowState
        {
            ResultSizeText = resultText,
            SavedPercentText = ratioText,
            StatusText = statusText,
            ProgressBar = pBar
        };

        var rowGrid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Name
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(75, GridUnitType.Pixel) });  // Original
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(15, GridUnitType.Pixel) });  // Arrow
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(75, GridUnitType.Pixel) });  // Compressed
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(55, GridUnitType.Pixel) });  // Ratio
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100, GridUnitType.Pixel) }); // Progress / Status

        var nameText = new TextBlock
        {
            Text = Path.GetFileName(file),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            ToolTip = file,
            Margin = new Thickness(2)
        };
        Grid.SetColumn(nameText, 0);
        rowGrid.Children.Add(nameText);

        long originalSize = 0;
        string origSizeStr = "Unknown";
        try
        {
            var fi = new FileInfo(file);
            originalSize = fi.Length;
            origSizeStr = FormatSize(originalSize);
        }
        catch { }

        var origText = new TextBlock
        {
            Text = origSizeStr,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Right,
            Opacity = 0.6
        };
        Grid.SetColumn(origText, 1);
        rowGrid.Children.Add(origText);

        var arrowText = new TextBlock
        {
            Text = "→",
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            Opacity = 0.4
        };
        Grid.SetColumn(arrowText, 2);
        rowGrid.Children.Add(arrowText);

        Grid.SetColumn(resultText, 3);
        rowGrid.Children.Add(resultText);

        Grid.SetColumn(ratioText, 4);
        rowGrid.Children.Add(ratioText);

        var statusContainer = new Grid { Margin = new Thickness(5, 0, 0, 0) };
        statusContainer.Children.Add(statusText);
        statusContainer.Children.Add(pBar);
        Grid.SetColumn(statusContainer, 5);
        rowGrid.Children.Add(statusContainer);

        state.RowGrid = rowGrid;
        return state;
    }

    private void OnRemoveClicked(object sender, RoutedEventArgs e)
    {
        int idx = FileListBox.SelectedIndex;
        if (idx >= 0 && idx < _files.Count)
        {
            string path = _files[idx];
            _files.RemoveAt(idx);
            _states.Remove(path);
            UpdateFileList();
            if (_files.Count > 0)
            {
                FileListBox.SelectedIndex = Math.Min(idx, _files.Count - 1);
            }
        }
    }

    private void OnClearClicked(object sender, RoutedEventArgs e)
    {
        _files.Clear();
        _states.Clear();
        UpdateFileList();
    }

    private void OnBrowseDestClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { InitialDirectory = DestDirTxt.Text };
        if (dlg.ShowDialog() == true)
        {
            DestDirTxt.Text = dlg.FolderName;
        }
    }

    private void OnCompRatioSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateRatioLabelText();
    }

    private async void OnCompressClicked(object sender, RoutedEventArgs e)
    {
        if (_files.Count == 0)
        {
            MessageBox.Show(TryFindResource("CompMsgAddFiles") as string ?? "Please add files (PDF, images, or videos) to compress.",
                TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string destDir = DestDirTxt.Text;
        if (string.IsNullOrWhiteSpace(destDir))
        {
            MessageBox.Show(TryFindResource("MsgSelectDest") as string ?? "Please select a destination path.",
                TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        LockUi(true);
        _cts = new CancellationTokenSource();

        int total = _files.Count;
        int completed = 0;
        var errors = new ConcurrentBag<(string File, string Error)>();

        OverallBar.Value = 0;
        OverallText.Text = string.Format(TryFindResource("ProgressOverall") as string ?? "Overall Progress: {0}% ({1}/{2})", 0, 0, total);

        bool stripMetadata = StripMetadataCheck.IsChecked == true;
        int compressionRatio = (int)CompRatioSlider.Value;

        bool hasVideos = _files.Any(f => f.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase));
        if (hasVideos && !_videoService.IsAvailable())
        {
            MessageBox.Show(
                "FFmpeg is required for video compression. Please ensure ffmpeg is installed in PATH or placed in '%LOCALAPPDATA%\\QuickTools\\bin\\ffmpeg.exe'.",
                TryFindResource("MsgWarning") as string ?? "Warning",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            LockUi(false);
            return;
        }

        foreach (var file in _files)
        {
            var state = _states[file];
            state.StatusText.SetResourceReference(TextBlock.TextProperty, "StatusCompressing");
            state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "WarningTextBrush");
            state.StatusText.Visibility = Visibility.Visible;
            state.ProgressBar.Visibility = Visibility.Collapsed;
        }

        bool wasCancelled = false;

        try
        {
            await Task.Run(async () =>
            {
                var options = new CompressionOptions
                {
                    CompressionRatio = compressionRatio,
                    StripMetadata = stripMetadata
                };

                var parallelOptions = new ParallelOptions
                {
                    MaxDegreeOfParallelism = Environment.ProcessorCount,
                    CancellationToken = _cts.Token
                };

                await Parallel.ForEachAsync(_files, parallelOptions, async (file, ct) =>
                {
                    var state = _states[file];
                    long origSize = 0;
                    try { origSize = new FileInfo(file).Length; } catch { }

                    try
                    {
                        string fileName = Path.GetFileName(file);
                        string destPath = Path.Combine(destDir, fileName);
                        string ext = Path.GetExtension(file);

                        if (ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                        {
                            destPath = Path.Combine(destDir, $"{Path.GetFileNameWithoutExtension(file)}_compressed.pdf");
                        }

                        IProgress<double>? progressReporter = ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase)
                            ? new Progress<double>(p =>
                            {
                                Dispatcher.Invoke(() =>
                                {
                                    state.StatusText.Visibility = Visibility.Collapsed;
                                    state.ProgressBar.Visibility = Visibility.Visible;
                                    state.ProgressBar.Value = p;
                                });
                            })
                            : null;

                        var compResult = await _compressionService.CompressAsync(file, destPath, options, progressReporter, ct);
                        long finalCompSize = compResult.CompressedSizeBytes;

                        Dispatcher.Invoke(() =>
                        {
                            state.ProgressBar.Visibility = Visibility.Collapsed;
                            state.StatusText.Visibility = Visibility.Visible;
                            state.ResultSizeText.Text = FormatSize(finalCompSize);
                            if (finalCompSize < origSize)
                            {
                                double savedPct = (origSize - finalCompSize) * 100.0 / origSize;
                                state.SavedPercentText.Text = $"-{savedPct:F0}%";
                                state.StatusText.SetResourceReference(TextBlock.TextProperty, "StatusCompressSuccess");
                                state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "SuccessTextBrush");
                            }
                            else
                            {
                                state.SavedPercentText.Text = "0%";
                                state.StatusText.SetResourceReference(TextBlock.TextProperty, "StatusCompressAlreadyOpt");
                                state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
                            }
                        });
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        errors.Add((file, ex.Message));
                        Dispatcher.Invoke(() =>
                        {
                            state.ProgressBar.Visibility = Visibility.Collapsed;
                            state.StatusText.Visibility = Visibility.Visible;
                            state.StatusText.SetResourceReference(TextBlock.TextProperty, "StatusCompressFailed");
                            state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "FailedTextBrush");
                        });
                    }
                    finally
                    {
                        Interlocked.Increment(ref completed);
                        Dispatcher.Invoke(() =>
                        {
                            double overallPct = (double)completed / total * 100;
                            OverallBar.Value = overallPct;
                            OverallText.Text = string.Format(TryFindResource("ProgressOverall") as string ?? "Overall Progress: {0}% ({1}/{2})", (int)overallPct, completed, total);
                        });
                    }
                });
            });
        }
        catch (OperationCanceledException)
        {
            wasCancelled = true;
        }

        LockUi(false);

        if (wasCancelled)
        {
            Dispatcher.Invoke(() =>
            {
                foreach (var file in _files)
                {
                    var state = _states[file];
                    if (state.StatusText.Text == (TryFindResource("StatusCompressing") as string ?? "Compressing..."))
                    {
                        state.StatusText.SetResourceReference(TextBlock.TextProperty, "StatusCancelled");
                        state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "WarningTextBrush");
                        state.ProgressBar.Visibility = Visibility.Collapsed;
                        state.StatusText.Visibility = Visibility.Visible;
                    }
                }
                OverallText.Text = TryFindResource("ProgressCancelled") as string ?? "Operation cancelled by user";
            });
            return;
        }

        if (errors.Count > 0)
        {
            string logDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuickTools", "logs");
            string logFile = Path.Combine(logDir, "compressor_errors.log");
            try
            {
                if (!Directory.Exists(logDir)) Directory.CreateDirectory(logDir);
                File.AppendAllLines(logFile, errors.Select(err => $"[{DateTime.Now}] {err.File}: {err.Error}"));
            }
            catch { }

            string summary = string.Format(TryFindResource("MsgBatchComplete") as string ?? "Batch Complete!\n\nSuccess: {0}\nFailed: {1}\nTotal: {2}", total - errors.Count, errors.Count, total);
            MessageBox.Show(summary, TryFindResource("MsgWarning") as string ?? "Batch Completed with Errors", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        else
        {
            MessageBox.Show(string.Format(TryFindResource("CompMsgSuccess") as string ?? "Successfully completed file compression! Compressed: {0}", total),
                TryFindResource("MsgSuccess") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void OnDragOverCheck(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effects = DragDropEffects.Copy;
        else e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private void OnFileListDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            foreach (var path in files)
            {
                if (Directory.Exists(path))
                {
                    try
                    {
                        var dirFiles = Directory.GetFiles(path, "*.*", SearchOption.AllDirectories)
                            .Where(f => f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ||
                                        SupportedImageExtensions.Contains(Path.GetExtension(f)) ||
                                        SupportedOfficeExtensions.Contains(Path.GetExtension(f)) ||
                                        SupportedCodeExtensions.Contains(Path.GetExtension(f)) ||
                                        SupportedSvgExtensions.Contains(Path.GetExtension(f)) ||
                                        SupportedVideoExtensions.Contains(Path.GetExtension(f)));
                        foreach (var f in dirFiles) AddFile(f);
                    }
                    catch { }
                }
                else if (File.Exists(path) && (path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ||
                                              SupportedImageExtensions.Contains(Path.GetExtension(path)) ||
                                              SupportedOfficeExtensions.Contains(Path.GetExtension(path)) ||
                                              SupportedCodeExtensions.Contains(Path.GetExtension(path)) ||
                                              SupportedSvgExtensions.Contains(Path.GetExtension(path)) ||
                                              SupportedVideoExtensions.Contains(Path.GetExtension(path))))
                {
                    AddFile(path);
                }
            }
            UpdateFileList();
        }
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        if (_cts != null && !_cts.IsCancellationRequested)
        {
            _cts.Cancel();
            CancelBtn.IsEnabled = false;
        }
    }

    private void LockUi(bool locked)
    {
        _isProcessing = locked;
        CompressBtn.IsEnabled = !locked;
        CancelBtn.Visibility = locked ? Visibility.Visible : Visibility.Collapsed;
        CancelBtn.IsEnabled = locked;
        AddBtn.IsEnabled = !locked;
        AddFolderBtn.IsEnabled = !locked;
        ClearBtn.IsEnabled = !locked;
        DestDirTxt.IsEnabled = !locked;
        StripMetadataCheck.IsEnabled = !locked;
        CompRatioSlider.IsEnabled = !locked;
    }

    private static void StyleListBox(ListBox listBox)
    {
        listBox.SetResourceReference(ListBox.BackgroundProperty, "InputBgBrush");
        listBox.SetResourceReference(ListBox.ForegroundProperty, "TextWhiteBrush");
        listBox.SetResourceReference(ListBox.BorderBrushProperty, "BorderBrush");
        listBox.HorizontalContentAlignment = HorizontalAlignment.Stretch;

        var style = new Style(typeof(ListBoxItem));
        style.Setters.Add(new Setter(ListBoxItem.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));

        var template = new ControlTemplate(typeof(ListBoxItem));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);

        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
        border.SetValue(Border.PaddingProperty, new Thickness(10, 8, 10, 8));
        border.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
        border.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        border.AppendChild(presenter);

        template.VisualTree = border;
        style.Setters.Add(new Setter(ListBoxItem.TemplateProperty, template));
        style.Setters.Add(new Setter(ListBoxItem.BackgroundProperty, Brushes.Transparent));

        var triggerHover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        triggerHover.Setters.Add(new Setter(ListBoxItem.BackgroundProperty, new DynamicResourceExtension("ButtonHoverBgBrush")));
        style.Triggers.Add(triggerHover);

        var triggerSelected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        triggerSelected.Setters.Add(new Setter(ListBoxItem.BackgroundProperty, new DynamicResourceExtension("AccentBrush")));
        triggerSelected.Setters.Add(new Setter(ListBoxItem.ForegroundProperty, Brushes.White));
        style.Triggers.Add(triggerSelected);

        listBox.ItemContainerStyle = style;
    }

    private void UpdateRatioLabelText()
    {
        if (CompRatioLabel != null && CompRatioSlider != null)
        {
            string template = TryFindResource("CompRatioLabel") as string ?? "Compression Ratio: {0}%";
            CompRatioLabel.Text = string.Format(template, (int)CompRatioSlider.Value);
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ImageMagick;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using QuickTools.Core.Abstractions;

namespace QuickTools.Desktop.Views;

/// <summary>
/// A graphical WPF UserControl providing the interface for bulk image format conversions.
/// </summary>
public partial class ImageConverterView : UserControl
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".heic", ".bmp", ".tiff", ".tif", ".gif", ".ico", ".tga"
    };

    private readonly List<string> _files = new();
    private readonly Dictionary<string, FileRowControls> _fileRows = new();
    private readonly ConcurrentBag<(string FilePath, string ErrorMessage)> _errors = new();
    private CancellationTokenSource? _cts;

    private string? _customDestDir;
    private int _completedCount;
    private int _totalCount;

    public ImageConverterView()
    {
        InitializeComponent();

        ThemeAndLocaleManager.ResourceChanged += RefreshLocalizedTexts;
        RefreshLocalizedTexts();
    }

    private void RefreshLocalizedTexts()
    {
        TitleText.Text = TryFindResource("ImgTitle") as string ?? "IMAGE CONVERTER";
        SubtitleText.Text = TryFindResource("ImgSubtitle") as string ?? "Batch convert images between popular formats.";

        AddFilesBtn.Content = TryFindResource("AddFiles") as string ?? "Add Files...";
        AddFolderBtn.Content = TryFindResource("AddFolder") as string ?? "Add Folder...";
        ClearBtn.Content = TryFindResource("ClearList") as string ?? "Clear List";
        SameDirRadio.Content = TryFindResource("SaveSource") as string ?? "Save in source directory";
        CustomDirRadio.Content = TryFindResource("SaveCustom") as string ?? "Save in custom directory...";
        ConvertBtn.Content = TryFindResource("ConvertBtn") as string ?? "CONVERT IMAGES";
        OpenLogBtn.Content = TryFindResource("OpenLog") as string ?? "Open Error Log";
        BrowseBtn.Content = TryFindResource("BrowseFolder") as string ?? "...";

        OnDestinationRadioChanged();
        UpdateFilesCountText();
        UpdateOverallProgressText();

        foreach (var kvp in _fileRows)
        {
            var controls = kvp.Value;
            if (controls.StatusLabel.Text == "Pending" || controls.StatusLabel.Text == "Oczekuje")
            {
                controls.StatusLabel.Text = TryFindResource("StatusPending") as string ?? "Pending";
            }
            else if (controls.StatusLabel.Text == "Processing" || controls.StatusLabel.Text == "Konwersja")
            {
                controls.StatusLabel.Text = TryFindResource("StatusProcessing") as string ?? "Processing";
            }
            else if (controls.StatusLabel.Text == "Completed" || controls.StatusLabel.Text == "Ukończono")
            {
                controls.StatusLabel.Text = TryFindResource("StatusCompleted") as string ?? "Completed";
            }
            else if (controls.StatusLabel.Text == "Failed" || controls.StatusLabel.Text == "Błąd")
            {
                controls.StatusLabel.Text = TryFindResource("StatusFailed") as string ?? "Failed";
            }
        }
    }

    private void UpdateFilesCountText()
    {
        string template = TryFindResource("SelectedCount") as string ?? "Files selected: {0}";
        FilesCountText.Text = string.Format(template, _files.Count);
    }

    private void UpdateOverallProgressText()
    {
        if (_completedCount == 0 && _totalCount == 0)
        {
            OverallProgressText.Text = TryFindResource("ProgressIdle") as string ?? "Overall Progress: Idle";
        }
        else
        {
            string template = TryFindResource("ProgressOverall") as string ?? "Overall Progress: {0}% ({1}/{2})";
            double percent = _totalCount > 0 ? (double)_completedCount / _totalCount * 100 : 0;
            OverallProgressText.Text = string.Format(template, (int)percent, _completedCount, _totalCount);
        }
    }

    private void UpdateWatermarkVisibility()
    {
        DragDropWatermark.Visibility = _files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnDestinationRadioChanged(object? sender = null, RoutedEventArgs? e = null)
    {
        if (SameDirRadio == null || CustomDirRadio == null || DestTextBox == null || BrowseBtn == null) return;

        if (SameDirRadio.IsChecked == true)
        {
            BrowseBtn.IsEnabled = false;
            DestTextBox.Text = TryFindResource("SaveSource") as string ?? "Save in source directory";
        }
        else
        {
            BrowseBtn.IsEnabled = true;
            DestTextBox.Text = _customDestDir ?? ThemeAndLocaleManager.DefaultOutputDir;
        }
    }

    private void OnAddFilesClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "Image Files|*.jpg;*.jpeg;*.png;*.webp;*.heic;*.bmp;*.tiff;*.tif;*.gif;*.ico;*.tga"
        };

        if (dlg.ShowDialog() == true)
        {
            AddFilesToList(dlg.FileNames);
        }
    }

    private void OnAddFolderClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Select Source Folder"
        };

        if (dlg.ShowDialog() == true)
        {
            try
            {
                var filesInFolder = Directory.EnumerateFiles(dlg.FolderName)
                    .Where(f => SupportedExtensions.Contains(System.IO.Path.GetExtension(f)));
                AddFilesToList(filesInFolder);
            }
            catch (Exception ex)
            {
                string msgTemplate = TryFindResource("MsgReadFolderError") as string ?? "Failed to read files from folder: {0}";
                MessageBox.Show(string.Format(msgTemplate, ex.Message), TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void AddFilesToList(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            if (_files.Contains(path)) continue;

            _files.Add(path);

            var rowGrid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Filename
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80, GridUnitType.Pixel) }); // Size
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90, GridUnitType.Pixel) }); // Status
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110, GridUnitType.Pixel) }); // Progress Bar

            var nameText = new TextBlock
            {
                Text = System.IO.Path.GetFileName(path),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = path,
                Margin = new Thickness(2)
            };
            nameText.SetResourceReference(TextBlock.ForegroundProperty, "TextWhiteBrush");
            Grid.SetColumn(nameText, 0);
            rowGrid.Children.Add(nameText);

            string sizeStr = "Unknown";
            try
            {
                var fi = new FileInfo(path);
                double len = fi.Length;
                sizeStr = len > 1024 * 1024 ? $"{(len / (1024 * 1024)):F1} MB" : $"{(len / 1024):F0} KB";
            }
            catch { }

            var sizeText = new TextBlock
            {
                Text = sizeStr,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = System.Windows.TextAlignment.Right,
                Margin = new Thickness(5, 0, 5, 0)
            };
            sizeText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
            Grid.SetColumn(sizeText, 1);
            rowGrid.Children.Add(sizeText);

            var statusText = new TextBlock
            {
                Text = TryFindResource("StatusPending") as string ?? "Pending",
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = System.Windows.TextAlignment.Center,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(2)
            };
            statusText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
            Grid.SetColumn(statusText, 2);
            rowGrid.Children.Add(statusText);

            var rowProgress = new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Height = 8,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(5, 0, 5, 0)
            };
            rowProgress.SetResourceReference(ProgressBar.BackgroundProperty, "InputBgBrush");
            rowProgress.SetResourceReference(ProgressBar.ForegroundProperty, "AccentBrush");
            Grid.SetColumn(rowProgress, 3);
            rowGrid.Children.Add(rowProgress);

            var rowBorder = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(4),
                Child = rowGrid
            };
            rowBorder.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");

            FileListPanel.Children.Add(rowBorder);
            _fileRows[path] = new FileRowControls
            {
                StatusLabel = statusText,
                ProgressBar = rowProgress
            };
        }

        UpdateFilesCountText();
        ConvertBtn.IsEnabled = _files.Count > 0;
        UpdateWatermarkVisibility();
    }

    private void OnClearClicked(object sender, RoutedEventArgs e)
    {
        _files.Clear();
        _fileRows.Clear();
        FileListPanel.Children.Clear();
        UpdateFilesCountText();
        ConvertBtn.IsEnabled = false;
        OverallProgressBar.Value = 0;
        UpdateOverallProgressText();
        OpenLogBtn.Visibility = Visibility.Collapsed;
        UpdateWatermarkVisibility();
    }

    private void OnBrowseFolderClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Select Destination Directory"
        };

        if (dlg.ShowDialog() == true)
        {
            _customDestDir = dlg.FolderName;
            DestTextBox.Text = _customDestDir;
        }
    }

    private async void OnConvertClicked(object sender, RoutedEventArgs e)
    {
        string destinationDir;
        if (SameDirRadio.IsChecked == true)
        {
            destinationDir = System.IO.Path.GetDirectoryName(_files[0]) ?? ThemeAndLocaleManager.DefaultOutputDir;
        }
        else
        {
            destinationDir = _customDestDir ?? ThemeAndLocaleManager.DefaultOutputDir;
        }

        SetControlsEnabledState(false);
        OpenLogBtn.Visibility = Visibility.Collapsed;
        _errors.Clear();
        _cts = new CancellationTokenSource();

        foreach (var file in _files)
        {
            if (_fileRows.TryGetValue(file, out var controls))
            {
                controls.StatusLabel.Text = TryFindResource("StatusPending") as string ?? "Pending";
                controls.StatusLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
                controls.ProgressBar.Visibility = Visibility.Visible;
                controls.ProgressBar.Value = 0;
            }
        }

        _completedCount = 0;
        _totalCount = _files.Count;
        OverallProgressBar.Value = 0;
        UpdateOverallProgressText();

        string? formatChoice = null;
        if (FormatComboBox.SelectedItem is ComboBoxItem item)
        {
            formatChoice = item.Content?.ToString();
        }
        else if (FormatComboBox.SelectedItem != null)
        {
            formatChoice = FormatComboBox.SelectedItem.ToString();
        }

        var targetFormat = formatChoice switch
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

        var engine = App.Services.GetRequiredService<IImageService>();
        bool wasCancelled = false;

        try
        {
            await Task.Run(async () =>
            {
                Func<string, Task> onFileStart = filePath =>
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        if (_fileRows.TryGetValue(filePath, out var controls))
                        {
                            controls.StatusLabel.Text = TryFindResource("StatusProcessing") as string ?? "Processing";
                            controls.StatusLabel.SetResourceReference(TextBlock.ForegroundProperty, "WarningTextBrush");
                        }
                    });
                    return Task.CompletedTask;
                };

                Action<string, int> onFileProgress = (filePath, percent) =>
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        if (_fileRows.TryGetValue(filePath, out var controls))
                        {
                            controls.ProgressBar.Value = percent;
                        }
                    });
                };

                Func<string, Task> onFileComplete = filePath =>
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        if (_fileRows.TryGetValue(filePath, out var controls))
                        {
                            controls.StatusLabel.Text = TryFindResource("StatusCompleted") as string ?? "Completed";
                            controls.StatusLabel.SetResourceReference(TextBlock.ForegroundProperty, "SuccessTextBrush");
                            controls.ProgressBar.Value = 100;
                        }
                        _completedCount++;
                        UpdateOverallProgress();
                    });
                    return Task.CompletedTask;
                };

                Action<string, Exception> onFileError = (filePath, ex) =>
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        if (_fileRows.TryGetValue(filePath, out var controls))
                        {
                            controls.StatusLabel.Text = TryFindResource("StatusFailed") as string ?? "Failed";
                            controls.StatusLabel.SetResourceReference(TextBlock.ForegroundProperty, "FailedTextBrush");
                            controls.ProgressBar.Value = 100;
                        }
                        _errors.Add((filePath, ex.Message));
                        _completedCount++;
                        UpdateOverallProgress();
                    });
                };

                await engine.ConvertBatchAsync(
                    _files,
                    destinationDir,
                    targetFormat,
                    onFileStart,
                    onFileProgress,
                    onFileComplete,
                    onFileError,
                    _cts.Token);
            });
        }
        catch (OperationCanceledException)
        {
            wasCancelled = true;
        }

        if (wasCancelled)
        {
            Dispatcher.Invoke(() =>
            {
                foreach (var file in _files)
                {
                    if (_fileRows.TryGetValue(file, out var controls))
                    {
                        if (controls.StatusLabel.Text == (TryFindResource("StatusProcessing") as string ?? "Processing") ||
                            controls.StatusLabel.Text == (TryFindResource("StatusPending") as string ?? "Pending"))
                        {
                            controls.StatusLabel.Text = TryFindResource("StatusCancelled") as string ?? "Cancelled";
                            controls.StatusLabel.SetResourceReference(TextBlock.ForegroundProperty, "WarningTextBrush");
                        }
                    }
                }
                OverallProgressText.Text = TryFindResource("ProgressCancelled") as string ?? "Operation cancelled by user";
                SetControlsEnabledState(true);
            });
        }
    }

    private void UpdateOverallProgress()
    {
        double percent = _totalCount > 0 ? (double)_completedCount / _totalCount * 100 : 0;
        OverallProgressBar.Value = percent;
        UpdateOverallProgressText();

        if (_completedCount == _totalCount && (_cts == null || !_cts.IsCancellationRequested))
        {
            OnBatchFinished();
        }
    }

    private void OnBatchFinished()
    {
        SetControlsEnabledState(true);

        int failed = _errors.Count;
        int succeeded = _totalCount - failed;

        string completeMsg = TryFindResource("MsgBatchComplete") as string ?? "Conversion batch completed!\n\nSuccessful: {0}\nFailed: {1}\nTotal: {2}";
        MessageBox.Show(
            string.Format(completeMsg, succeeded, failed, _totalCount),
            TryFindResource("MsgSuccess") as string ?? "Batch Complete",
            MessageBoxButton.OK,
            failed > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information
        );

        if (failed > 0)
        {
            WriteErrorsToLog();
            OpenLogBtn.Visibility = Visibility.Visible;
        }
    }

    private static string LogFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QuickTools", "logs", "converter_errors.log"
    );

    private void WriteErrorsToLog()
    {
        try
        {
            string logPath = LogFilePath;
            string? dir = Path.GetDirectoryName(logPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            using var writer = new StreamWriter(logPath, append: true);
            writer.WriteLine($"--- Conversion Batch started at {DateTime.Now} ---");
            foreach (var err in _errors)
            {
                writer.WriteLine($"File: {err.FilePath}");
                writer.WriteLine($"Error: {err.ErrorMessage}");
                writer.WriteLine();
            }
        }
        catch { }
    }

    private void OnOpenLogClicked(object sender, RoutedEventArgs e)
    {
        string logPath = LogFilePath;
        if (File.Exists(logPath))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = logPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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

    private void SetControlsEnabledState(bool isEnabled)
    {
        AddFilesBtn.IsEnabled = isEnabled;
        AddFolderBtn.IsEnabled = isEnabled;
        ClearBtn.IsEnabled = isEnabled;
        FormatComboBox.IsEnabled = isEnabled;
        SameDirRadio.IsEnabled = isEnabled;
        CustomDirRadio.IsEnabled = isEnabled;
        if (isEnabled && CustomDirRadio.IsChecked == true)
        {
            BrowseBtn.IsEnabled = true;
        }
        else
        {
            BrowseBtn.IsEnabled = false;
        }
        ConvertBtn.IsEnabled = isEnabled && _files.Count > 0;
        CancelBtn.Visibility = isEnabled ? Visibility.Collapsed : Visibility.Visible;
        CancelBtn.IsEnabled = !isEnabled;
    }

    private void OnFileListDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void OnFileListDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            var pathsToAdd = new List<string>();
            foreach (var path in files)
            {
                if (Directory.Exists(path))
                {
                    try
                    {
                        var folderFiles = Directory.EnumerateFiles(path)
                            .Where(f => SupportedExtensions.Contains(System.IO.Path.GetExtension(f)));
                        pathsToAdd.AddRange(folderFiles);
                    }
                    catch { }
                }
                else if (File.Exists(path) && SupportedExtensions.Contains(System.IO.Path.GetExtension(path)))
                {
                    pathsToAdd.Add(path);
                }
            }
            if (pathsToAdd.Count > 0)
            {
                AddFilesToList(pathsToAdd);
            }
            e.Handled = true;
        }
    }
}

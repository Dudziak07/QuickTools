using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace ImageConverter;

/// <summary>
/// A graphical WPF UserControl providing a unified, single-screen interface for mixed lossless compression of images and PDFs.
/// </summary>
public class CompressorView : UserControl
{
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

    private ListBox _fileListBox = null!;
    private readonly List<string> _files = new();
    private readonly Dictionary<string, CompressionRowState> _states = new();
    
    private TextBox _destDirTxt = null!;
    private CheckBox _stripMetadataCheck = null!;
    private Slider _compRatioSlider = null!;
    private TextBlock _compRatioLabel = null!;
    private TextBlock _dragDropWatermark = null!;
    private ProgressBar _overallBar = null!;
    private TextBlock _overallText = null!;
    private Button _compressBtn = null!;
    private Button _addBtn = null!;
    private Button _addFolderBtn = null!;
    private Button _clearBtn = null!;

    private TextBlock _titleText = null!;
    private TextBlock _subtitleText = null!;

    private bool _isProcessing;

    private class CompressionRowState
    {
        public Grid RowGrid { get; set; } = null!;
        public TextBlock ResultSizeText { get; set; } = null!;
        public TextBlock SavedPercentText { get; set; } = null!;
        public TextBlock StatusText { get; set; } = null!;
        public ProgressBar ProgressBar { get; set; } = null!;
    }

    public CompressorView()
    {
        SetResourceReference(BackgroundProperty, "WindowBgBrush");
        SetResourceReference(ForegroundProperty, "TextWhiteBrush");

        CreateMainLayout();

        ThemeAndLocaleManager.ResourceChanged += RefreshLocalization;
        RefreshLocalization();
    }

    private void CreateMainLayout()
    {
        var rootGrid = new Grid { Margin = new Thickness(10) };
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Workspace
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Compress button

        // Header Panel
        var headerPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 15) };
        _titleText = new TextBlock
        {
            FontSize = 24,
            FontWeight = FontWeights.Bold
        };
        _titleText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");

        _subtitleText = new TextBlock
        {
            FontSize = 11,
            Margin = new Thickness(2, 2, 0, 0)
        };
        _subtitleText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");

        headerPanel.Children.Add(_titleText);
        headerPanel.Children.Add(_subtitleText);
        Grid.SetRow(headerPanel, 0);
        rootGrid.Children.Add(headerPanel);

        // Workspace Split Grid (Left / Right)
        var workspaceGrid = new Grid();
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(15, GridUnitType.Pixel) });
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280, GridUnitType.Pixel) });

        // Left side: File List Panel
        var fileListGrid = new Grid();
        fileListGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // File Toolbar
        fileListGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // List
        fileListGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fileListGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80, GridUnitType.Pixel) });

        // File Toolbar
        var fileToolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) };
        _addBtn = new Button { Margin = new Thickness(0, 0, 5, 0) };
        StyleButton(_addBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        _addBtn.Click += OnAddFilesClicked;

        _addFolderBtn = new Button { Margin = new Thickness(0, 0, 5, 0) };
        StyleButton(_addFolderBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        _addFolderBtn.Click += OnAddFolderClicked;

        _clearBtn = new Button();
        StyleButton(_clearBtn, "ButtonRedBgBrush", "ButtonRedTextBrush", "ButtonRedHoverBgBrush");
        _clearBtn.Click += (s, e) => { _files.Clear(); _states.Clear(); UpdateFileList(); };

        fileToolbar.Children.Add(_addBtn);
        fileToolbar.Children.Add(_addFolderBtn);
        fileToolbar.Children.Add(_clearBtn);
        Grid.SetRow(fileToolbar, 0);
        Grid.SetColumn(fileToolbar, 0);
        fileListGrid.Children.Add(fileToolbar);

        // ListBox Wrapper (to overlay Watermark text)
        var listWrapper = new Grid { Margin = new Thickness(0, 5, 10, 5) };
        _fileListBox = new ListBox { AllowDrop = true };
        StyleListBox(_fileListBox);
        _fileListBox.DragOver += OnDragOverCheck;
        _fileListBox.Drop += OnFileListDrop;
        listWrapper.Children.Add(_fileListBox);

        _dragDropWatermark = new TextBlock
        {
            FontSize = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.4,
            IsHitTestVisible = false
        };
        _dragDropWatermark.SetResourceReference(TextBlock.TextProperty, "DragDropPrompt");
        _dragDropWatermark.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
        listWrapper.Children.Add(_dragDropWatermark);
        Grid.SetRow(listWrapper, 1);
        Grid.SetColumn(listWrapper, 0);
        fileListGrid.Children.Add(listWrapper);

        // Side Action Buttons (Remove)
        var removePanel = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(5, 5, 5, 0) };
        var removeBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(removeBtn, "ButtonRedBgBrush", "ButtonRedTextBrush", "ButtonRedHoverBgBrush");
        removeBtn.SetResourceReference(ContentControl.ContentProperty, "PdfMergeRemove");
        removeBtn.Click += OnRemoveClicked;
        removePanel.Children.Add(removeBtn);
        Grid.SetRow(removePanel, 1);
        Grid.SetColumn(removePanel, 1);
        fileListGrid.Children.Add(removePanel);

        Grid.SetColumn(fileListGrid, 0);
        workspaceGrid.Children.Add(fileListGrid);

        // Right side: Options and overall progress ScrollViewer
        var rightScrollView = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var rightPanel = new StackPanel();

        // 1. Options Card
        var optionsPanel = new StackPanel();
        var optHeader = new TextBlock { FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
        optHeader.SetResourceReference(TextBlock.TextProperty, "CompHeaderOptions");
        optHeader.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        optionsPanel.Children.Add(optHeader);

        var infoText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(0, 5, 0, 5), Opacity = 0.7 };
        infoText.SetResourceReference(TextBlock.TextProperty, "CompInfoLossless");
        infoText.SetResourceReference(TextBlock.ForegroundProperty, "TextWhiteBrush");
        optionsPanel.Children.Add(infoText);

        _stripMetadataCheck = new CheckBox { IsChecked = true, Margin = new Thickness(0, 8, 0, 2) };
        _stripMetadataCheck.SetResourceReference(CheckBox.ContentProperty, "CompLabelStrip");
        _stripMetadataCheck.SetResourceReference(CheckBox.ForegroundProperty, "TextWhiteBrush");
        optionsPanel.Children.Add(_stripMetadataCheck);

        // Compression Ratio Slider
        _compRatioLabel = new TextBlock { FontSize = 11, Margin = new Thickness(0, 10, 0, 2) };
        _compRatioLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextWhiteBrush");
        optionsPanel.Children.Add(_compRatioLabel);

        _compRatioSlider = new Slider
        {
            Minimum = 1,
            Maximum = 100,
            Value = 50,
            IsSnapToTickEnabled = true,
            TickFrequency = 1,
            Margin = new Thickness(0, 2, 0, 8)
        };
        _compRatioSlider.ValueChanged += (s, e) => UpdateRatioLabelText();
        optionsPanel.Children.Add(_compRatioSlider);

        var optionsCard = CreateControlContainer(optionsPanel);
        optionsCard.Margin = new Thickness(0, 0, 0, 10);
        rightPanel.Children.Add(optionsCard);

        // 2. Destination Directory Card
        var destPanel = new StackPanel();
        var destHeader = new TextBlock { FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
        destHeader.SetResourceReference(TextBlock.TextProperty, "CompHeaderDest");
        destHeader.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        destPanel.Children.Add(destHeader);

        var destGrid = new Grid();
        destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _destDirTxt = new TextBox { Text = ThemeAndLocaleManager.DefaultOutputDir, Padding = new Thickness(5), VerticalAlignment = VerticalAlignment.Center };
        _destDirTxt.SetResourceReference(TextBox.BackgroundProperty, "InputBgBrush");
        _destDirTxt.SetResourceReference(TextBox.ForegroundProperty, "TextWhiteBrush");
        _destDirTxt.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
        Grid.SetColumn(_destDirTxt, 0);
        destGrid.Children.Add(_destDirTxt);

        var browseBtn = new Button { Margin = new Thickness(5, 0, 0, 0), Width = 40 };
        StyleButton(browseBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        browseBtn.SetResourceReference(ContentControl.ContentProperty, "BrowseFolder");
        browseBtn.Click += (s, e) => {
            var dlg = new OpenFolderDialog { InitialDirectory = _destDirTxt.Text };
            if (dlg.ShowDialog() == true) _destDirTxt.Text = dlg.FolderName;
        };
        Grid.SetColumn(browseBtn, 1);
        destGrid.Children.Add(browseBtn);
        destPanel.Children.Add(destGrid);

        var destCard = CreateControlContainer(destPanel);
        destCard.Margin = new Thickness(0, 0, 0, 10);
        rightPanel.Children.Add(destCard);

        // 3. Overall Progress Card
        var progressPanel = new StackPanel { Margin = new Thickness(5, 5, 5, 0) };
        _overallText = new TextBlock { FontSize = 11, Margin = new Thickness(0, 0, 0, 5) };
        _overallText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
        _overallText.SetResourceReference(TextBlock.TextProperty, "ProgressIdle");
        progressPanel.Children.Add(_overallText);

        _overallBar = new ProgressBar { Height = 10, Minimum = 0, Maximum = 100, Value = 0 };
        _overallBar.SetResourceReference(ProgressBar.BackgroundProperty, "InputBgBrush");
        _overallBar.SetResourceReference(ProgressBar.ForegroundProperty, "AccentBrush");
        _overallBar.SetResourceReference(ProgressBar.BorderBrushProperty, "BorderBrush");
        progressPanel.Children.Add(_overallBar);
        rightPanel.Children.Add(progressPanel);

        rightScrollView.Content = rightPanel;
        Grid.SetColumn(rightScrollView, 2);
        workspaceGrid.Children.Add(rightScrollView);

        Grid.SetRow(workspaceGrid, 1);
        rootGrid.Children.Add(workspaceGrid);

        // Action Button
        _compressBtn = new Button { Height = 45, FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 10, 0, 0) };
        StyleButton(_compressBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        _compressBtn.SetResourceReference(ContentControl.ContentProperty, "CompBtn");
        _compressBtn.Click += OnCompressClicked;
        Grid.SetRow(_compressBtn, 2);
        rootGrid.Children.Add(_compressBtn);

        Content = rootGrid;
    }

    private void RefreshLocalization()
    {
        _titleText.Text = TryFindResource("CompTitle") as string ?? "FILE COMPRESSOR";
        _subtitleText.Text = TryFindResource("CompSubtitle") as string ?? "Lossless compression for images and PDF documents to reduce file size.";

        _addBtn.Content = TryFindResource("AddFiles") as string ?? "Add Files...";
        _addFolderBtn.Content = TryFindResource("AddFolder") as string ?? "Add Folder...";
        _clearBtn.Content = TryFindResource("ClearList") as string ?? "Clear List";

        if (!_isProcessing)
        {
            _overallText.Text = TryFindResource("ProgressIdle") as string ?? "Overall Progress: Idle";
        }

        // Repopulate default destination folder if appropriate
        if (string.IsNullOrWhiteSpace(_destDirTxt?.Text) || _destDirTxt.Text == Environment.GetFolderPath(Environment.SpecialFolder.Desktop))
        {
            if (_destDirTxt != null) _destDirTxt.Text = ThemeAndLocaleManager.DefaultOutputDir;
        }

        UpdateRatioLabelText();
        UpdateFileList();
    }

    private void UpdateFileList()
    {
        _fileListBox.Items.Clear();
        foreach (var file in _files)
        {
            _fileListBox.Items.Add(_states[file].RowGrid);
        }
        _dragDropWatermark.Visibility = _files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string FormatSize(long bytes)
    {
        double len = bytes;
        return len > 1024 * 1024 ? $"{(len / (1024 * 1024)):F1} MB" : $"{(len / 1024):F0} KB";
    }

    // LIST POPULATION HANDLERS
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

        // Construct grid row layout once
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
        int idx = _fileListBox.SelectedIndex;
        if (idx >= 0 && idx < _files.Count)
        {
            string path = _files[idx];
            _files.RemoveAt(idx);
            _states.Remove(path);
            UpdateFileList();
            if (_files.Count > 0)
            {
                _fileListBox.SelectedIndex = Math.Min(idx, _files.Count - 1);
            }
        }
    }

    // BATCH COMPRESSION COORDINATOR
    private async void OnCompressClicked(object sender, RoutedEventArgs e)
    {
        if (_files.Count == 0)
        {
            MessageBox.Show(TryFindResource("CompMsgAddFiles") as string ?? "Please add files (PDF, images, or videos) to compress.",
                TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string destDir = _destDirTxt.Text;
        if (string.IsNullOrWhiteSpace(destDir))
        {
            MessageBox.Show(TryFindResource("MsgSelectDest") as string ?? "Please select a destination path.",
                TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        LockUi(true);

        int total = _files.Count;
        int completed = 0;
        var errors = new ConcurrentBag<(string File, string Error)>();

        _overallBar.Value = 0;
        _overallText.Text = string.Format(TryFindResource("ProgressOverall") as string ?? "Overall Progress: {0}% ({1}/{2})", 0, 0, total);

        bool stripMetadata = _stripMetadataCheck.IsChecked == true;
        int compressionRatio = (int)_compRatioSlider.Value;

        // If there are MP4 files, check and set up FFmpeg
        bool hasVideos = _files.Any(f => f.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase));
        if (hasVideos && !VideoCompressorEngine.IsFFmpegAvailable())
        {
            Dispatcher.Invoke(() =>
            {
                _overallText.Text = string.Format(TryFindResource("StatusDownloadingFFmpeg") as string ?? "Downloading FFmpeg engine... {0}%", 0);
                _overallBar.Value = 0;
            });

            try
            {
                await Task.Run(async () =>
                {
                    await VideoCompressorEngine.DownloadFFmpegAsync(progress =>
                    {
                        Dispatcher.Invoke(() =>
                        {
                            _overallText.Text = string.Format(TryFindResource("StatusDownloadingFFmpeg") as string ?? "Downloading FFmpeg engine... {0}%", (int)progress);
                            _overallBar.Value = progress;
                        });
                    });
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to download FFmpeg: {ex.Message}\n\nPlease install FFmpeg manually or try again.",
                    TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                LockUi(false);
                return;
            }
        }

        foreach (var file in _files)
        {
            var state = _states[file];
            state.StatusText.SetResourceReference(TextBlock.TextProperty, "StatusCompressing");
            state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "WarningTextBrush");
            state.StatusText.Visibility = Visibility.Visible;
            state.ProgressBar.Visibility = Visibility.Collapsed;
        }

        await Task.Run(async () =>
        {
            var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount };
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

                    bool isPdf = ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase);
                    if (isPdf)
                    {
                        destPath = Path.Combine(destDir, $"{Path.GetFileNameWithoutExtension(file)}_compressed.pdf");
                    }

                    string tempPath = Path.Combine(Path.GetTempPath(), $"quicktools_comp_{Guid.NewGuid()}{ext}");

                    try
                    {
                        if (isPdf)
                        {
                            await Task.Run(() => PdfEngine.CompressPdf(file, tempPath, stripMetadata), ct);
                        }
                        else if (SupportedOfficeExtensions.Contains(ext))
                        {
                            await Task.Run(() => OfficeCompressorEngine.CompressOfficeDocument(file, tempPath, stripMetadata), ct);
                        }
                        else if (SupportedSvgExtensions.Contains(ext))
                        {
                            await Task.Run(() => SvgCompressorEngine.CompressSvg(file, tempPath, stripMetadata), ct);
                        }
                        else if (SupportedCodeExtensions.Contains(ext))
                        {
                            await Task.Run(() => CodeCompressorEngine.MinifyFile(file, tempPath, ext, stripMetadata), ct);
                        }
                        else if (SupportedVideoExtensions.Contains(ext))
                        {
                            await VideoCompressorEngine.CompressVideoAsync(file, tempPath, compressionRatio, stripMetadata, progress =>
                            {
                                Dispatcher.Invoke(() =>
                                {
                                    state.StatusText.Visibility = Visibility.Collapsed;
                                    state.ProgressBar.Visibility = Visibility.Visible;
                                    state.ProgressBar.Value = progress;
                                });
                            }, ct);
                        }
                        else
                        {
                            await ImageCompressorEngine.CompressImageAsync(file, tempPath, stripMetadata, compressionRatio, ct);
                        }

                        long tempSize = 0;
                        if (File.Exists(tempPath))
                        {
                            tempSize = new FileInfo(tempPath).Length;
                        }

                        if (tempSize > 0 && tempSize < origSize)
                        {
                            if (File.Exists(destPath)) File.Delete(destPath);
                            File.Move(tempPath, destPath);
                        }
                        else
                        {
                            if (File.Exists(destPath)) File.Delete(destPath);
                            File.Copy(file, destPath);
                        }
                    }
                    finally
                    {
                        if (File.Exists(tempPath))
                        {
                            try { File.Delete(tempPath); } catch { }
                        }
                    }

                    long finalCompSize = new FileInfo(destPath).Length;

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
                        _overallBar.Value = overallPct;
                        _overallText.Text = string.Format(TryFindResource("ProgressOverall") as string ?? "Overall Progress: {0}% ({1}/{2})", (int)overallPct, completed, total);
                    });
                }
            });
        });

        LockUi(false);

        if (errors.Count > 0)
        {
            string logFile = Path.Combine(destDir, "compressor_errors.log");
            try
            {
                File.WriteAllLines(logFile, errors.Select(err => $"[{DateTime.Now}] {err.File}: {err.Error}"));
                MessageBox.Show(string.Format(TryFindResource("MsgBatchComplete") as string ?? "Batch Complete!\n\nSuccess: {0}\nFailed: {1}\nTotal: {2}", total - errors.Count, errors.Count, total) + 
                    $"\n\nErrors logged to: {logFile}",
                    TryFindResource("MsgWarning") as string ?? "Batch Completed with Errors", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch { }
        }
        else
        {
            MessageBox.Show(string.Format(TryFindResource("CompMsgSuccess") as string ?? "Successfully completed file compression! Compressed: {0}", total),
                TryFindResource("MsgSuccess") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    // DRAG AND DROP DETECTION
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

    // COMPONENT LOCKING & STYLING HELPERS
    private void LockUi(bool locked)
    {
        _isProcessing = locked;
        _compressBtn.IsEnabled = !locked;
        _addBtn.IsEnabled = !locked;
        _addFolderBtn.IsEnabled = !locked;
        _clearBtn.IsEnabled = !locked;
        _destDirTxt.IsEnabled = !locked;
        _stripMetadataCheck.IsEnabled = !locked;
        _compRatioSlider.IsEnabled = !locked;
    }

    private static Border CreateControlContainer(UIElement content)
    {
        var border = new Border { Padding = new Thickness(15), Child = content };
        border.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        return border;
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

    private static void StyleButton(Button btn, string bgKey, string fgKey, string hoverBgKey)
    {
        btn.SetResourceReference(Button.BackgroundProperty, bgKey);
        btn.SetResourceReference(Button.ForegroundProperty, fgKey);
        btn.BorderThickness = new Thickness(0);
        btn.Padding = new Thickness(15, 6, 15, 6);
        btn.FontWeight = FontWeights.Bold;
        btn.Cursor = Cursors.Hand;

        var template = new ControlTemplate(typeof(Button));
        var borderFactory = new FrameworkElementFactory(typeof(Border)) { Name = "ButtonBorder" };
        borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));

        var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        presenterFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenterFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenterFactory.SetValue(ContentPresenter.MarginProperty, new TemplateBindingExtension(Button.PaddingProperty));

        borderFactory.AppendChild(presenterFactory);
        template.VisualTree = borderFactory;

        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension(hoverBgKey), "ButtonBorder"));
        template.Triggers.Add(hoverTrigger);

        btn.Template = template;
    }

    private void UpdateRatioLabelText()
    {
        if (_compRatioLabel != null && _compRatioSlider != null)
        {
            string template = TryFindResource("CompRatioLabel") as string ?? "Compression Ratio: {0}%";
            _compRatioLabel.Text = string.Format(template, (int)_compRatioSlider.Value);
        }
    }
}

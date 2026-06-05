using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
/// A graphical WPF UserControl providing unified, lossless compression tools for images and PDF documents.
/// </summary>
public class CompressorView : UserControl
{
    private static readonly HashSet<string> SupportedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".bmp", ".tiff", ".tif", ".gif", ".ico", ".tga", ".heic"
    };

    // Tab 1: Images
    private ListBox _imagesListBox = null!;
    private readonly List<string> _imagesFiles = new();
    private readonly Dictionary<string, CompressionRowState> _imagesStates = new();
    private TextBox _imagesDestDirTxt = null!;
    private TextBlock _imagesDragDropWatermark = null!;
    private ProgressBar _imagesOverallBar = null!;
    private TextBlock _imagesOverallText = null!;
    private Button _imagesCompressBtn = null!;
    private Button _imagesAddBtn = null!;
    private Button _imagesAddFolderBtn = null!;
    private Button _imagesClearBtn = null!;

    // Tab 2: PDF
    private ListBox _pdfListBox = null!;
    private readonly List<string> _pdfFiles = new();
    private readonly Dictionary<string, CompressionRowState> _pdfStates = new();
    private TextBox _pdfDestDirTxt = null!;
    private TextBlock _pdfDragDropWatermark = null!;
    private ProgressBar _pdfOverallBar = null!;
    private TextBlock _pdfOverallText = null!;
    private Button _pdfCompressBtn = null!;
    private Button _pdfAddBtn = null!;
    private Button _pdfAddFolderBtn = null!;
    private Button _pdfClearBtn = null!;

    // Translation labels references
    private TextBlock _titleText = null!;
    private TextBlock _subtitleText = null!;
    private TabItem _tabImagesItem = null!;
    private TabItem _tabPdfItem = null!;

    private bool _isProcessing;

    private class CompressionRowState
    {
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
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Workspace (TabControl)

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

        // Workspace TabControl
        var tabControl = new TabControl();
        StyleTabControl(tabControl);

        _tabImagesItem = CreateTabItem("TabCompImages", CreateImagesTabContent());
        _tabPdfItem = CreateTabItem("TabCompPdf", CreatePdfTabContent());

        tabControl.Items.Add(_tabImagesItem);
        tabControl.Items.Add(_tabPdfItem);

        Grid.SetRow(tabControl, 1);
        rootGrid.Children.Add(tabControl);

        Content = rootGrid;
    }

    private UIElement CreateImagesTabContent()
    {
        var mainGrid = new Grid { Margin = new Thickness(10) };
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Workspace
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Dest path
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Compress button

        // Workspace Split Grid (Left / Right)
        var workspaceGrid = new Grid();
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(15, GridUnitType.Pixel) });
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380, GridUnitType.Pixel) });

        // Left side: File List Panel
        var fileListGrid = new Grid();
        fileListGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // File Toolbar
        fileListGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // List
        fileListGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fileListGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120, GridUnitType.Pixel) });

        // File Toolbar
        var fileToolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) };
        _imagesAddBtn = new Button { Margin = new Thickness(0, 0, 5, 0) };
        StyleButton(_imagesAddBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        _imagesAddBtn.Click += OnImagesAddFilesClicked;

        _imagesAddFolderBtn = new Button { Margin = new Thickness(0, 0, 5, 0) };
        StyleButton(_imagesAddFolderBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        _imagesAddFolderBtn.Click += OnImagesAddFolderClicked;

        _imagesClearBtn = new Button();
        StyleButton(_imagesClearBtn, "ButtonRedBgBrush", "ButtonRedTextBrush", "ButtonRedHoverBgBrush");
        _imagesClearBtn.Click += (s, e) => { _imagesFiles.Clear(); _imagesStates.Clear(); UpdateImagesList(); };

        fileToolbar.Children.Add(_imagesAddBtn);
        fileToolbar.Children.Add(_imagesAddFolderBtn);
        fileToolbar.Children.Add(_imagesClearBtn);
        Grid.SetRow(fileToolbar, 0);
        Grid.SetColumn(fileToolbar, 0);
        fileListGrid.Children.Add(fileToolbar);

        // ListBox
        _imagesListBox = new ListBox { AllowDrop = true, Margin = new Thickness(0, 5, 10, 5) };
        StyleListBox(_imagesListBox);
        _imagesListBox.DragOver += OnDragOverCheck;
        _imagesListBox.Drop += OnImagesFileListDrop;
        Grid.SetRow(_imagesListBox, 1);
        Grid.SetColumn(_imagesListBox, 0);
        
        var listWrapper = new Grid { Margin = new Thickness(0, 5, 10, 5) };
        listWrapper.Children.Add(_imagesListBox);

        _imagesDragDropWatermark = new TextBlock
        {
            FontSize = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.4,
            IsHitTestVisible = false
        };
        _imagesDragDropWatermark.SetResourceReference(TextBlock.TextProperty, "DragDropPrompt");
        _imagesDragDropWatermark.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
        listWrapper.Children.Add(_imagesDragDropWatermark);
        Grid.SetRow(listWrapper, 1);
        Grid.SetColumn(listWrapper, 0);
        fileListGrid.Children.Add(listWrapper);

        // Sidebar buttons for list box (Remove)
        var removePanel = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, 0, 0) };
        var removeBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(removeBtn, "ButtonRedBgBrush", "ButtonRedTextBrush", "ButtonRedHoverBgBrush");
        removeBtn.SetResourceReference(ContentControl.ContentProperty, "PdfMergeRemove");
        removeBtn.Click += OnImagesRemoveClicked;
        removePanel.Children.Add(removeBtn);
        Grid.SetRow(removePanel, 1);
        Grid.SetColumn(removePanel, 1);
        fileListGrid.Children.Add(removePanel);

        Grid.SetColumn(fileListGrid, 0);
        workspaceGrid.Children.Add(fileListGrid);

        // Right side: Options and overall progress ScrollViewer
        var rightScrollView = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var rightPanel = new StackPanel();

        // 1. Lossless Options Card
        var optionsPanel = new StackPanel();
        var optHeader = new TextBlock { FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
        optHeader.SetResourceReference(TextBlock.TextProperty, "CompHeaderOptions");
        optHeader.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        optionsPanel.Children.Add(optHeader);

        var stripCheck = new CheckBox { IsChecked = true, Margin = new Thickness(0, 5, 0, 8), IsEnabled = false }; // Metadata removal is automatic in engine
        stripCheck.SetResourceReference(ContentControl.ContentProperty, "CompLabelStrip");
        stripCheck.SetResourceReference(Control.ForegroundProperty, "TextWhiteBrush");
        optionsPanel.Children.Add(stripCheck);

        var infoText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(0, 5, 0, 5), Opacity = 0.7 };
        infoText.SetResourceReference(TextBlock.TextProperty, "CompInfoLossless");
        infoText.SetResourceReference(TextBlock.ForegroundProperty, "TextWhiteBrush");
        optionsPanel.Children.Add(infoText);

        var optionsCard = CreateControlContainer(optionsPanel);
        optionsCard.Margin = new Thickness(0, 0, 0, 10);
        rightPanel.Children.Add(optionsCard);

        // 2. Dest Directory Card
        var destPanel = new StackPanel();
        var destHeader = new TextBlock { FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
        destHeader.SetResourceReference(TextBlock.TextProperty, "CompHeaderDest");
        destHeader.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        destPanel.Children.Add(destHeader);

        var destGrid = new Grid();
        destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _imagesDestDirTxt = new TextBox { Text = ThemeAndLocaleManager.DefaultOutputDir, Padding = new Thickness(5), VerticalAlignment = VerticalAlignment.Center };
        _imagesDestDirTxt.SetResourceReference(TextBox.BackgroundProperty, "InputBgBrush");
        _imagesDestDirTxt.SetResourceReference(TextBox.ForegroundProperty, "TextWhiteBrush");
        _imagesDestDirTxt.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
        Grid.SetColumn(_imagesDestDirTxt, 0);
        destGrid.Children.Add(_imagesDestDirTxt);

        var browseBtn = new Button { Margin = new Thickness(5, 0, 0, 0), Width = 40 };
        StyleButton(browseBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        browseBtn.SetResourceReference(ContentControl.ContentProperty, "BrowseFolder");
        browseBtn.Click += (s, e) => {
            var dlg = new OpenFolderDialog { InitialDirectory = _imagesDestDirTxt.Text };
            if (dlg.ShowDialog() == true) _imagesDestDirTxt.Text = dlg.FolderName;
        };
        Grid.SetColumn(browseBtn, 1);
        destGrid.Children.Add(browseBtn);
        destPanel.Children.Add(destGrid);

        var destCard = CreateControlContainer(destPanel);
        destCard.Margin = new Thickness(0, 0, 0, 10);
        rightPanel.Children.Add(destCard);

        // 3. Overall Progress
        var progressPanel = new StackPanel { Margin = new Thickness(5, 5, 5, 0) };
        _imagesOverallText = new TextBlock { FontSize = 11, Margin = new Thickness(0, 0, 0, 5) };
        _imagesOverallText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
        _imagesOverallText.SetResourceReference(TextBlock.TextProperty, "ProgressIdle");
        progressPanel.Children.Add(_imagesOverallText);

        _imagesOverallBar = new ProgressBar { Height = 10, Minimum = 0, Maximum = 100, Value = 0 };
        _imagesOverallBar.SetResourceReference(ProgressBar.BackgroundProperty, "InputBgBrush");
        _imagesOverallBar.SetResourceReference(ProgressBar.ForegroundProperty, "AccentBrush");
        _imagesOverallBar.SetResourceReference(ProgressBar.BorderBrushProperty, "BorderBrush");
        progressPanel.Children.Add(_imagesOverallBar);
        rightPanel.Children.Add(progressPanel);

        rightScrollView.Content = rightPanel;
        Grid.SetColumn(rightScrollView, 2);
        workspaceGrid.Children.Add(rightScrollView);

        Grid.SetRow(workspaceGrid, 0);
        mainGrid.Children.Add(workspaceGrid);

        // Action Button Row
        _imagesCompressBtn = new Button { Height = 45, FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 10, 0, 0) };
        StyleButton(_imagesCompressBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        _imagesCompressBtn.SetResourceReference(ContentControl.ContentProperty, "CompBtnImages");
        _imagesCompressBtn.Click += OnCompressImagesClicked;
        Grid.SetRow(_imagesCompressBtn, 2);
        mainGrid.Children.Add(_imagesCompressBtn);

        return mainGrid;
    }

    private UIElement CreatePdfTabContent()
    {
        var mainGrid = new Grid { Margin = new Thickness(10) };
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Workspace
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Dest path
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Compress button

        // Workspace Split Grid (Left / Right)
        var workspaceGrid = new Grid();
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(15, GridUnitType.Pixel) });
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380, GridUnitType.Pixel) });

        // Left side: File List Panel
        var fileListGrid = new Grid();
        fileListGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // File Toolbar
        fileListGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // List
        fileListGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fileListGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120, GridUnitType.Pixel) });

        // File Toolbar
        var fileToolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) };
        _pdfAddBtn = new Button { Margin = new Thickness(0, 0, 5, 0) };
        StyleButton(_pdfAddBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        _pdfAddBtn.Click += OnPdfAddFilesClicked;

        _pdfAddFolderBtn = new Button { Margin = new Thickness(0, 0, 5, 0) };
        StyleButton(_pdfAddFolderBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        _pdfAddFolderBtn.Click += OnPdfAddFolderClicked;

        _pdfClearBtn = new Button();
        StyleButton(_pdfClearBtn, "ButtonRedBgBrush", "ButtonRedTextBrush", "ButtonRedHoverBgBrush");
        _pdfClearBtn.Click += (s, e) => { _pdfFiles.Clear(); _pdfStates.Clear(); UpdatePdfList(); };

        fileToolbar.Children.Add(_pdfAddBtn);
        fileToolbar.Children.Add(_pdfAddFolderBtn);
        fileToolbar.Children.Add(_pdfClearBtn);
        Grid.SetRow(fileToolbar, 0);
        Grid.SetColumn(fileToolbar, 0);
        fileListGrid.Children.Add(fileToolbar);

        // ListBox
        _pdfListBox = new ListBox { AllowDrop = true, Margin = new Thickness(0, 5, 10, 5) };
        StyleListBox(_pdfListBox);
        _pdfListBox.DragOver += OnDragOverCheck;
        _pdfListBox.Drop += OnPdfFileListDrop;
        Grid.SetRow(_pdfListBox, 1);
        Grid.SetColumn(_pdfListBox, 0);

        var listWrapper = new Grid { Margin = new Thickness(0, 5, 10, 5) };
        listWrapper.Children.Add(_pdfListBox);

        _pdfDragDropWatermark = new TextBlock
        {
            FontSize = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.4,
            IsHitTestVisible = false
        };
        _pdfDragDropWatermark.SetResourceReference(TextBlock.TextProperty, "DragDropPrompt");
        _pdfDragDropWatermark.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
        listWrapper.Children.Add(_pdfDragDropWatermark);
        Grid.SetRow(listWrapper, 1);
        Grid.SetColumn(listWrapper, 0);
        fileListGrid.Children.Add(listWrapper);

        // Sidebar buttons for list box (Remove)
        var removePanel = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, 0, 0) };
        var removeBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(removeBtn, "ButtonRedBgBrush", "ButtonRedTextBrush", "ButtonRedHoverBgBrush");
        removeBtn.SetResourceReference(ContentControl.ContentProperty, "PdfMergeRemove");
        removeBtn.Click += OnPdfRemoveClicked;
        removePanel.Children.Add(removeBtn);
        Grid.SetRow(removePanel, 1);
        Grid.SetColumn(removePanel, 1);
        fileListGrid.Children.Add(removePanel);

        Grid.SetColumn(fileListGrid, 0);
        workspaceGrid.Children.Add(fileListGrid);

        // Right side: Options and overall progress ScrollViewer
        var rightScrollView = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var rightPanel = new StackPanel();

        // 1. Lossless Options Card
        var optionsPanel = new StackPanel();
        var optHeader = new TextBlock { FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
        optHeader.SetResourceReference(TextBlock.TextProperty, "CompHeaderOptions");
        optHeader.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        optionsPanel.Children.Add(optHeader);

        var infoText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(0, 5, 0, 5), Opacity = 0.7 };
        infoText.SetResourceReference(TextBlock.TextProperty, "CompInfoLossless");
        infoText.SetResourceReference(TextBlock.ForegroundProperty, "TextWhiteBrush");
        optionsPanel.Children.Add(infoText);

        var optionsCard = CreateControlContainer(optionsPanel);
        optionsCard.Margin = new Thickness(0, 0, 0, 10);
        rightPanel.Children.Add(optionsCard);

        // 2. Dest Directory Card
        var destPanel = new StackPanel();
        var destHeader = new TextBlock { FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
        destHeader.SetResourceReference(TextBlock.TextProperty, "CompHeaderDest");
        destHeader.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        destPanel.Children.Add(destHeader);

        var destGrid = new Grid();
        destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        destGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _pdfDestDirTxt = new TextBox { Text = ThemeAndLocaleManager.DefaultOutputDir, Padding = new Thickness(5), VerticalAlignment = VerticalAlignment.Center };
        _pdfDestDirTxt.SetResourceReference(TextBox.BackgroundProperty, "InputBgBrush");
        _pdfDestDirTxt.SetResourceReference(TextBox.ForegroundProperty, "TextWhiteBrush");
        _pdfDestDirTxt.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
        Grid.SetColumn(_pdfDestDirTxt, 0);
        destGrid.Children.Add(_pdfDestDirTxt);

        var browseBtn = new Button { Margin = new Thickness(5, 0, 0, 0), Width = 40 };
        StyleButton(browseBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        browseBtn.SetResourceReference(ContentControl.ContentProperty, "BrowseFolder");
        browseBtn.Click += (s, e) => {
            var dlg = new OpenFolderDialog { InitialDirectory = _pdfDestDirTxt.Text };
            if (dlg.ShowDialog() == true) _pdfDestDirTxt.Text = dlg.FolderName;
        };
        Grid.SetColumn(browseBtn, 1);
        destGrid.Children.Add(browseBtn);
        destPanel.Children.Add(destGrid);

        var destCard = CreateControlContainer(destPanel);
        destCard.Margin = new Thickness(0, 0, 0, 10);
        rightPanel.Children.Add(destCard);

        // 3. Overall Progress
        var progressPanel = new StackPanel { Margin = new Thickness(5, 5, 5, 0) };
        _pdfOverallText = new TextBlock { FontSize = 11, Margin = new Thickness(0, 0, 0, 5) };
        _pdfOverallText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
        _pdfOverallText.SetResourceReference(TextBlock.TextProperty, "ProgressIdle");
        progressPanel.Children.Add(_pdfOverallText);

        _pdfOverallBar = new ProgressBar { Height = 10, Minimum = 0, Maximum = 100, Value = 0 };
        _pdfOverallBar.SetResourceReference(ProgressBar.BackgroundProperty, "InputBgBrush");
        _pdfOverallBar.SetResourceReference(ProgressBar.ForegroundProperty, "AccentBrush");
        _pdfOverallBar.SetResourceReference(ProgressBar.BorderBrushProperty, "BorderBrush");
        progressPanel.Children.Add(_pdfOverallBar);
        rightPanel.Children.Add(progressPanel);

        rightScrollView.Content = rightPanel;
        Grid.SetColumn(rightScrollView, 2);
        workspaceGrid.Children.Add(rightScrollView);

        Grid.SetRow(workspaceGrid, 0);
        mainGrid.Children.Add(workspaceGrid);

        // Action Button Row
        _pdfCompressBtn = new Button { Height = 45, FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 10, 0, 0) };
        StyleButton(_pdfCompressBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        _pdfCompressBtn.SetResourceReference(ContentControl.ContentProperty, "CompBtnPdf");
        _pdfCompressBtn.Click += OnCompressPdfClicked;
        Grid.SetRow(_pdfCompressBtn, 2);
        mainGrid.Children.Add(_pdfCompressBtn);

        return mainGrid;
    }

    private void RefreshLocalization()
    {
        _titleText.Text = TryFindResource("CompTitle") as string ?? "FILE COMPRESSOR";
        _subtitleText.Text = TryFindResource("CompSubtitle") as string ?? "Lossless compression for images and PDF documents to reduce file size.";

        _tabImagesItem.Header = TryFindResource("TabCompImages") as string ?? "Compress Images";
        _tabPdfItem.Header = TryFindResource("TabCompPdf") as string ?? "Compress PDF";

        _imagesAddBtn.Content = TryFindResource("AddFiles") as string ?? "Add Files...";
        _imagesAddFolderBtn.Content = TryFindResource("AddFolder") as string ?? "Add Folder...";
        _imagesClearBtn.Content = TryFindResource("ClearList") as string ?? "Clear List";

        _pdfAddBtn.Content = TryFindResource("AddFiles") as string ?? "Add Files...";
        _pdfAddFolderBtn.Content = TryFindResource("AddFolder") as string ?? "Add Folder...";
        _pdfClearBtn.Content = TryFindResource("ClearList") as string ?? "Clear List";

        if (!_isProcessing)
        {
            _imagesOverallText.Text = TryFindResource("ProgressIdle") as string ?? "Overall Progress: Idle";
            _pdfOverallText.Text = TryFindResource("ProgressIdle") as string ?? "Overall Progress: Idle";
        }

        // Repopulate destination folders from defaults if they contain default templates
        if (string.IsNullOrWhiteSpace(_imagesDestDirTxt?.Text) || _imagesDestDirTxt.Text == Environment.GetFolderPath(Environment.SpecialFolder.Desktop))
        {
            if (_imagesDestDirTxt != null) _imagesDestDirTxt.Text = ThemeAndLocaleManager.DefaultOutputDir;
        }
        if (string.IsNullOrWhiteSpace(_pdfDestDirTxt?.Text) || _pdfDestDirTxt.Text == Environment.GetFolderPath(Environment.SpecialFolder.Desktop))
        {
            if (_pdfDestDirTxt != null) _pdfDestDirTxt.Text = ThemeAndLocaleManager.DefaultOutputDir;
        }

        UpdateImagesList();
        UpdatePdfList();
    }

    // LIST VIEWS POPULATION
    private void UpdateImagesList()
    {
        _imagesListBox.Items.Clear();
        foreach (var file in _imagesFiles)
        {
            _imagesListBox.Items.Add(CreateFileRowItem(file, _imagesStates[file]));
        }
        _imagesDragDropWatermark.Visibility = _imagesFiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdatePdfList()
    {
        _pdfListBox.Items.Clear();
        foreach (var file in _pdfFiles)
        {
            _pdfListBox.Items.Add(CreateFileRowItem(file, _pdfStates[file]));
        }
        _pdfDragDropWatermark.Visibility = _pdfFiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private Grid CreateFileRowItem(string file, CompressionRowState state)
    {
        var rowGrid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) }); // Name
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(85, GridUnitType.Pixel) });  // Original
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20, GridUnitType.Pixel) });  // Arrow
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(85, GridUnitType.Pixel) });  // Compressed
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70, GridUnitType.Pixel) });  // Ratio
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

        Grid.SetColumn(state.ResultSizeText, 3);
        rowGrid.Children.Add(state.ResultSizeText);

        Grid.SetColumn(state.SavedPercentText, 4);
        rowGrid.Children.Add(state.SavedPercentText);

        // Container for status
        var statusContainer = new Grid { Margin = new Thickness(5, 0, 0, 0) };
        statusContainer.Children.Add(state.StatusText);
        statusContainer.Children.Add(state.ProgressBar);
        Grid.SetColumn(statusContainer, 5);
        rowGrid.Children.Add(statusContainer);

        return rowGrid;
    }

    private static string FormatSize(long bytes)
    {
        double len = bytes;
        return len > 1024 * 1024 ? $"{(len / (1024 * 1024)):F1} MB" : $"{(len / 1024):F0} KB";
    }

    // ACTIONS: IMAGES COMPRESSION
    private void OnImagesAddFilesClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Multiselect = true, Filter = "Supported Images|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.tiff;*.tif;*.gif;*.ico;*.tga;*.heic" };
        if (dlg.ShowDialog() == true)
        {
            foreach (var file in dlg.FileNames) AddImageFile(file);
            UpdateImagesList();
        }
    }

    private void OnImagesAddFolderClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog() == true)
        {
            try
            {
                var files = Directory.GetFiles(dlg.FolderName, "*.*", SearchOption.AllDirectories)
                    .Where(f => SupportedImageExtensions.Contains(Path.GetExtension(f)));
                foreach (var file in files) AddImageFile(file);
                UpdateImagesList();
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(TryFindResource("MsgReadFolderError") as string ?? "Failed to read folder: {0}", ex.Message),
                    TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void AddImageFile(string path)
    {
        if (!_imagesFiles.Contains(path))
        {
            _imagesFiles.Add(path);
            _imagesStates[path] = CreateInitialRowState();
        }
    }

    private CompressionRowState CreateInitialRowState()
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
            Text = TryFindResource("StatusCompressPending") as string ?? "Pending",
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            FontSize = 10,
            FontWeight = FontWeights.Bold
        };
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

        return new CompressionRowState
        {
            ResultSizeText = resultText,
            SavedPercentText = ratioText,
            StatusText = statusText,
            ProgressBar = pBar
        };
    }

    private void OnImagesRemoveClicked(object sender, RoutedEventArgs e)
    {
        int idx = _imagesListBox.SelectedIndex;
        if (idx >= 0 && idx < _imagesFiles.Count)
        {
            string path = _imagesFiles[idx];
            _imagesFiles.RemoveAt(idx);
            _imagesStates.Remove(path);
            UpdateImagesList();
            if (_imagesFiles.Count > 0)
            {
                _imagesListBox.SelectedIndex = Math.Min(idx, _imagesFiles.Count - 1);
            }
        }
    }

    private async void OnCompressImagesClicked(object sender, RoutedEventArgs e)
    {
        if (_imagesFiles.Count == 0)
        {
            MessageBox.Show(TryFindResource("CompMsgAddImages") as string ?? "Please add images to compress.",
                TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string destDir = _imagesDestDirTxt.Text;
        if (string.IsNullOrWhiteSpace(destDir))
        {
            MessageBox.Show(TryFindResource("MsgSelectDest") as string ?? "Please select a destination path.",
                TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        LockUi(true);

        int total = _imagesFiles.Count;
        int completed = 0;
        var errors = new ConcurrentBag<(string File, string Error)>();

        _imagesOverallBar.Value = 0;
        _imagesOverallText.Text = string.Format(TryFindResource("ProgressOverall") as string ?? "Overall Progress: {0}% ({1}/{2})", 0, 0, total);

        foreach (var file in _imagesFiles)
        {
            var state = _imagesStates[file];
            state.StatusText.Text = TryFindResource("StatusCompressing") as string ?? "Compressing";
            state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "WarningTextBrush");
            state.StatusText.Visibility = Visibility.Visible;
            state.ProgressBar.Visibility = Visibility.Collapsed;
        }

        await Task.Run(async () =>
        {
            var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount };
            await Parallel.ForEachAsync(_imagesFiles, parallelOptions, async (file, ct) =>
            {
                var state = _imagesStates[file];
                long origSize = 0;
                try { origSize = new FileInfo(file).Length; } catch { }

                try
                {
                    string fileName = Path.GetFileName(file);
                    string destPath = Path.Combine(destDir, fileName);

                    await ImageCompressorEngine.CompressImageAsync(file, destPath, ct);

                    long compSize = new FileInfo(destPath).Length;

                    Dispatcher.Invoke(() =>
                    {
                        state.ResultSizeText.Text = FormatSize(compSize);
                        if (compSize < origSize)
                        {
                            double savedPct = (origSize - compSize) * 100.0 / origSize;
                            state.SavedPercentText.Text = $"-{savedPct:F0}%";
                            state.StatusText.Text = TryFindResource("StatusCompressSuccess") as string ?? "Completed";
                            state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "SuccessTextBrush");
                        }
                        else
                        {
                            state.SavedPercentText.Text = "0%";
                            state.StatusText.Text = TryFindResource("StatusCompressAlreadyOpt") as string ?? "Already optimized";
                            state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
                        }
                    });
                }
                catch (Exception ex)
                {
                    errors.Add((file, ex.Message));
                    Dispatcher.Invoke(() =>
                    {
                        state.StatusText.Text = TryFindResource("StatusCompressFailed") as string ?? "Failed";
                        state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "FailedTextBrush");
                    });
                }
                finally
                {
                    Interlocked.Increment(ref completed);
                    Dispatcher.Invoke(() =>
                    {
                        double overallPct = (double)completed / total * 100;
                        _imagesOverallBar.Value = overallPct;
                        _imagesOverallText.Text = string.Format(TryFindResource("ProgressOverall") as string ?? "Overall Progress: {0}% ({1}/{2})", (int)overallPct, completed, total);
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
            MessageBox.Show(string.Format(TryFindResource("CompMsgSuccessImages") as string ?? "Successfully compressed {0} images!", total),
                TryFindResource("MsgSuccess") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    // ACTIONS: PDF COMPRESSION
    private void OnPdfAddFilesClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Multiselect = true, Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            foreach (var file in dlg.FileNames) AddPdfFile(file);
            UpdatePdfList();
        }
    }

    private void OnPdfAddFolderClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog() == true)
        {
            try
            {
                var files = Directory.GetFiles(dlg.FolderName, "*.pdf", SearchOption.AllDirectories);
                foreach (var file in files) AddPdfFile(file);
                UpdatePdfList();
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(TryFindResource("MsgReadFolderError") as string ?? "Failed to read folder: {0}", ex.Message),
                    TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void AddPdfFile(string path)
    {
        if (!_pdfFiles.Contains(path))
        {
            _pdfFiles.Add(path);
            _pdfStates[path] = CreateInitialRowState();
        }
    }

    private void OnPdfRemoveClicked(object sender, RoutedEventArgs e)
    {
        int idx = _pdfListBox.SelectedIndex;
        if (idx >= 0 && idx < _pdfFiles.Count)
        {
            string path = _pdfFiles[idx];
            _pdfFiles.RemoveAt(idx);
            _pdfStates.Remove(path);
            UpdatePdfList();
            if (_pdfFiles.Count > 0)
            {
                _pdfListBox.SelectedIndex = Math.Min(idx, _pdfFiles.Count - 1);
            }
        }
    }

    private async void OnCompressPdfClicked(object sender, RoutedEventArgs e)
    {
        if (_pdfFiles.Count == 0)
        {
            MessageBox.Show(TryFindResource("CompMsgAddPdf") as string ?? "Please add PDF files to compress.",
                TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string destDir = _pdfDestDirTxt.Text;
        if (string.IsNullOrWhiteSpace(destDir))
        {
            MessageBox.Show(TryFindResource("MsgSelectDest") as string ?? "Please select a destination path.",
                TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        LockUi(true);

        int total = _pdfFiles.Count;
        int completed = 0;
        var errors = new ConcurrentBag<(string File, string Error)>();

        _pdfOverallBar.Value = 0;
        _pdfOverallText.Text = string.Format(TryFindResource("ProgressOverall") as string ?? "Overall Progress: {0}% ({1}/{2})", 0, 0, total);

        foreach (var file in _pdfFiles)
        {
            var state = _pdfStates[file];
            state.StatusText.Text = TryFindResource("StatusCompressing") as string ?? "Compressing";
            state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "WarningTextBrush");
            state.StatusText.Visibility = Visibility.Visible;
            state.ProgressBar.Visibility = Visibility.Collapsed;
        }

        await Task.Run(async () =>
        {
            var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount };
            await Parallel.ForEachAsync(_pdfFiles, parallelOptions, async (file, ct) =>
            {
                var state = _pdfStates[file];
                long origSize = 0;
                try { origSize = new FileInfo(file).Length; } catch { }

                try
                {
                    string fileName = Path.GetFileNameWithoutExtension(file);
                    string destPath = Path.Combine(destDir, $"{fileName}_compressed.pdf");

                    // Compression is CPU intensive, wrapping inside Task
                    await Task.Run(() => PdfEngine.CompressPdf(file, destPath), ct);

                    long compSize = new FileInfo(destPath).Length;

                    // Ensure size didn't increase (PDF compression can sometimes keep same size if already compressed)
                    if (compSize >= origSize)
                    {
                        // Delete compressed and copy original instead
                        try
                        {
                            File.Delete(destPath);
                            File.Copy(file, destPath, true);
                            compSize = origSize;
                        }
                        catch { }
                    }

                    Dispatcher.Invoke(() =>
                    {
                        state.ResultSizeText.Text = FormatSize(compSize);
                        if (compSize < origSize)
                        {
                            double savedPct = (origSize - compSize) * 100.0 / origSize;
                            state.SavedPercentText.Text = $"-{savedPct:F0}%";
                            state.StatusText.Text = TryFindResource("StatusCompressSuccess") as string ?? "Completed";
                            state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "SuccessTextBrush");
                        }
                        else
                        {
                            state.SavedPercentText.Text = "0%";
                            state.StatusText.Text = TryFindResource("StatusCompressAlreadyOpt") as string ?? "Already optimized";
                            state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
                        }
                    });
                }
                catch (Exception ex)
                {
                    errors.Add((file, ex.Message));
                    Dispatcher.Invoke(() =>
                    {
                        state.StatusText.Text = TryFindResource("StatusCompressFailed") as string ?? "Failed";
                        state.StatusText.SetResourceReference(TextBlock.ForegroundProperty, "FailedTextBrush");
                    });
                }
                finally
                {
                    Interlocked.Increment(ref completed);
                    Dispatcher.Invoke(() =>
                    {
                        double overallPct = (double)completed / total * 100;
                        _pdfOverallBar.Value = overallPct;
                        _pdfOverallText.Text = string.Format(TryFindResource("ProgressOverall") as string ?? "Overall Progress: {0}% ({1}/{2})", (int)overallPct, completed, total);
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
            MessageBox.Show(string.Format(TryFindResource("CompMsgSuccessPdf") as string ?? "Successfully compressed {0} PDF files!", total),
                TryFindResource("MsgSuccess") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    // DRAG AND DROP HANDLERS
    private void OnDragOverCheck(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effects = DragDropEffects.Copy;
        else e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private void OnImagesFileListDrop(object sender, DragEventArgs e)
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
                            .Where(f => SupportedImageExtensions.Contains(Path.GetExtension(f)));
                        foreach (var f in dirFiles) AddImageFile(f);
                    }
                    catch { }
                }
                else if (File.Exists(path) && SupportedImageExtensions.Contains(Path.GetExtension(path)))
                {
                    AddImageFile(path);
                }
            }
            UpdateImagesList();
        }
    }

    private void OnPdfFileListDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            foreach (var path in files)
            {
                if (Directory.Exists(path))
                {
                    try
                    {
                        var dirFiles = Directory.GetFiles(path, "*.pdf", SearchOption.AllDirectories);
                        foreach (var f in dirFiles) AddPdfFile(f);
                    }
                    catch { }
                }
                else if (File.Exists(path) && path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    AddPdfFile(path);
                }
            }
            UpdatePdfList();
        }
    }

    // HELPERS FOR STYLING (MATCHING APPLICATION THEME)
    private void LockUi(bool locked)
    {
        _isProcessing = locked;
        _imagesCompressBtn.IsEnabled = !locked;
        _pdfCompressBtn.IsEnabled = !locked;
        _imagesAddBtn.IsEnabled = !locked;
        _imagesAddFolderBtn.IsEnabled = !locked;
        _imagesClearBtn.IsEnabled = !locked;
        _pdfAddBtn.IsEnabled = !locked;
        _pdfAddFolderBtn.IsEnabled = !locked;
        _pdfClearBtn.IsEnabled = !locked;
        _imagesDestDirTxt.IsEnabled = !locked;
        _pdfDestDirTxt.IsEnabled = !locked;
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

        var style = new Style(typeof(ListBoxItem));
        var template = new ControlTemplate(typeof(ListBoxItem));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        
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
        btn.SetResourceReference(Button.BorderBrushProperty, "BorderBrush");
        btn.BorderThickness = new Thickness(1);
        btn.Padding = new Thickness(12, 6, 12, 6);

        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
        border.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { RelativeSource = RelativeSource.TemplatedParent });

        var contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
        contentPresenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        contentPresenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(contentPresenter);

        template.VisualTree = border;

        var trigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        trigger.Setters.Add(new Setter(Button.BackgroundProperty, new DynamicResourceExtension(hoverBgKey)));
        template.Triggers.Add(trigger);

        btn.Template = template;
    }

    private static TabItem CreateTabItem(string resourceKey, UIElement content)
    {
        var tabItem = new TabItem { Content = content };
        tabItem.SetResourceReference(HeaderedContentControl.HeaderProperty, resourceKey);
        return tabItem;
    }

    private static void StyleTabControl(TabControl tabControl)
    {
        tabControl.SetResourceReference(TabControl.BackgroundProperty, "WindowBgBrush");
        tabControl.SetResourceReference(TabControl.BorderBrushProperty, "BorderBrush");
        tabControl.BorderThickness = new Thickness(0, 1, 0, 0);

        var tabItemStyle = new Style(typeof(TabItem));
        tabItemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(15, 8, 15, 8)));
        tabItemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        tabItemStyle.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("TextGreyBrush")));
        tabItemStyle.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent));
        tabItemStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0, 0, 0, 2)));

        var template = new ControlTemplate(typeof(TabItem));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { RelativeSource = RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderThicknessProperty, new Binding("BorderThickness") { RelativeSource = RelativeSource.TemplatedParent });
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);
        template.VisualTree = border;

        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("TextWhiteBrush")));
        template.Triggers.Add(hoverTrigger);

        var selectedTrigger = new Trigger { Property = TabItem.IsSelectedProperty, Value = true };
        selectedTrigger.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("AccentBrush")));
        selectedTrigger.Setters.Add(new Setter(Control.BorderBrushProperty, new DynamicResourceExtension("AccentBrush")));
        template.Triggers.Add(selectedTrigger);

        tabItemStyle.Setters.Add(new Setter(Control.TemplateProperty, template));
        tabControl.ItemContainerStyle = tabItemStyle;
    }
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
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
using MagickFormat = ImageMagick.MagickFormat;

using Microsoft.Extensions.DependencyInjection;
using QuickTools.Core.Abstractions;

namespace QuickTools.Desktop;

/// <summary>
/// A graphical WPF user control providing the interface for bulk image format conversions.
/// </summary>
public class ImageConverterView : UserControl
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".heic", ".bmp", ".tiff", ".tif", ".gif", ".ico", ".tga"
    };

    private readonly List<string> _files = new();
    private readonly Dictionary<string, FileRowControls> _fileRows = new();
    private readonly ConcurrentBag<(string FilePath, string ErrorMessage)> _errors = new();
    private TextBlock _dragDropWatermark = null!;

    private string? _customDestDir;
    private int _completedCount;
    private int _totalCount;

    // UI Element References
    private StackPanel _fileListPanel = null!;
    private TextBlock _filesCountText = null!;
    private Button _convertBtn = null!;
    private Button _openLogBtn = null!;
    private ComboBox _formatComboBox = null!;
    private RadioButton _sameDirRadio = null!;
    private RadioButton _customDirRadio = null!;
    private TextBox _destTextBox = null!;
    private Button _browseBtn = null!;
    private ProgressBar _overallProgressBar = null!;
    private TextBlock _overallProgressText = null!;
    private Button _addFilesBtn = null!;
    private Button _addFolderBtn = null!;
    private Button _clearBtn = null!;

    public ImageConverterView()
    {
        SetResourceReference(BackgroundProperty, "WindowBgBrush");
        SetResourceReference(ForegroundProperty, "TextWhiteBrush");
        
        CreateMainLayout();

        // Subscribe to resource changed event
        ThemeAndLocaleManager.ResourceChanged += RefreshLocalizedTexts;

        // Perform initial translation load
        RefreshLocalizedTexts();
    }

    private void CreateMainLayout()
    {
        // Root grid layout
        var rootGrid = new Grid { Margin = new Thickness(10) };
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Workspace

        // Header Panel
        var headerPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 15) };
        var titleText = new TextBlock
        {
            FontSize = 24,
            FontWeight = FontWeights.Bold
        };
        titleText.SetResourceReference(TextBlock.TextProperty, "ImgTitle");
        titleText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");

        var subtitleText = new TextBlock
        {
            FontSize = 11,
            Margin = new Thickness(2, 2, 0, 0)
        };
        subtitleText.SetResourceReference(TextBlock.TextProperty, "ImgSubtitle");
        subtitleText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");

        headerPanel.Children.Add(titleText);
        headerPanel.Children.Add(subtitleText);
        Grid.SetRow(headerPanel, 0);
        rootGrid.Children.Add(headerPanel);

        // Workspace Grid (Split into Left Column: Files, Right Column: Settings)
        var workspaceGrid = new Grid();
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Left side
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300, GridUnitType.Pixel) }); // Right side
        Grid.SetRow(workspaceGrid, 1);
        rootGrid.Children.Add(workspaceGrid);

        // --- LEFT COLUMN: FILES & PROGRESS LIST ---
        var leftPanel = new Grid { Margin = new Thickness(0, 0, 10, 0) };
        leftPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // File Toolbar
        leftPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // File Scroll Container
        leftPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Bottom Count

        // File Toolbar
        var fileToolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) };
        _addFilesBtn = new Button { Margin = new Thickness(0, 0, 5, 0) };
        StyleButton(_addFilesBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        _addFilesBtn.Click += OnAddFilesClicked;

        _addFolderBtn = new Button { Margin = new Thickness(0, 0, 5, 0) };
        StyleButton(_addFolderBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        _addFolderBtn.Click += OnAddFolderClicked;

        _clearBtn = new Button();
        StyleButton(_clearBtn, "ButtonRedBgBrush", "ButtonRedTextBrush", "ButtonRedHoverBgBrush");
        _clearBtn.Click += OnClearClicked;

        fileToolbar.Children.Add(_addFilesBtn);
        fileToolbar.Children.Add(_addFolderBtn);
        fileToolbar.Children.Add(_clearBtn);
        Grid.SetRow(fileToolbar, 0);
        leftPanel.Children.Add(fileToolbar);

        // File Scroll Container
        var fileScrollBorder = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Margin = new Thickness(0, 5, 0, 5),
            AllowDrop = true
        };
        fileScrollBorder.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        fileScrollBorder.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        fileScrollBorder.DragOver += OnFileListDragOver;
        fileScrollBorder.Drop += OnFileListDrop;

        var containerGrid = new Grid();

        var fileScrollView = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(8)
        };
        _fileListPanel = new StackPanel { Orientation = Orientation.Vertical };
        fileScrollView.Content = _fileListPanel;
        containerGrid.Children.Add(fileScrollView);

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
        containerGrid.Children.Add(_dragDropWatermark);

        fileScrollBorder.Child = containerGrid;
        Grid.SetRow(fileScrollBorder, 1);
        leftPanel.Children.Add(fileScrollBorder);

        // File Stats Count
        _filesCountText = new TextBlock
        {
            FontSize = 12,
            Margin = new Thickness(2, 2, 0, 0)
        };
        _filesCountText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
        Grid.SetRow(_filesCountText, 2);
        leftPanel.Children.Add(_filesCountText);

        Grid.SetColumn(leftPanel, 0);
        workspaceGrid.Children.Add(leftPanel);

        // --- RIGHT COLUMN: SETTINGS PANEL ---
        var rightPanel = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };

        // Card 1: Format Selector
        var formatCard = CreateSettingsCard("FormatHeader");
        _formatComboBox = new ComboBox
        {
            Padding = new Thickness(6, 4, 6, 4),
            FontWeight = FontWeights.Bold
        };
        _formatComboBox.SetResourceReference(ComboBox.BackgroundProperty, "CardBgBrush");
        _formatComboBox.SetResourceReference(ComboBox.ForegroundProperty, "TextWhiteBrush");
        _formatComboBox.SetResourceReference(ComboBox.BorderBrushProperty, "BorderBrush");

        // Create custom ControlTemplate for ComboBox to fully override Windows OS Aero2 style
        var comboBoxTemplate = new ControlTemplate(typeof(ComboBox));
        var gridFactory = new FrameworkElementFactory(typeof(Grid));

        // ToggleButton inside ComboBox Template
        var toggleButtonTemplate = new ControlTemplate(typeof(ToggleButton));
        var tbBorder = new FrameworkElementFactory(typeof(Border));
        tbBorder.SetValue(Border.BackgroundProperty, new DynamicResourceExtension("CardBgBrush"));
        tbBorder.SetValue(Border.BorderBrushProperty, new DynamicResourceExtension("BorderBrush"));
        tbBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        tbBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));

        var arrowPath = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
        arrowPath.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M 0 0 L 4 4 L 8 0 Z"));
        arrowPath.SetValue(System.Windows.Shapes.Path.FillProperty, new DynamicResourceExtension("TextWhiteBrush"));
        arrowPath.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
        arrowPath.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        arrowPath.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 12, 0));

        tbBorder.AppendChild(arrowPath);
        toggleButtonTemplate.VisualTree = tbBorder;

        // ToggleButton triggers (for hover and checked states)
        var tbHoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        tbHoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("ButtonHoverBgBrush")));
        toggleButtonTemplate.Triggers.Add(tbHoverTrigger);

        var tbCheckedTrigger = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        tbCheckedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("ButtonHoverBgBrush")));
        toggleButtonTemplate.Triggers.Add(tbCheckedTrigger);

        var toggleButtonFactory = new FrameworkElementFactory(typeof(ToggleButton));
        toggleButtonFactory.SetValue(ToggleButton.TemplateProperty, toggleButtonTemplate);
        
        var isCheckedBinding = new Binding("IsDropDownOpen")
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent),
            Mode = BindingMode.TwoWay
        };
        toggleButtonFactory.SetBinding(ToggleButton.IsCheckedProperty, isCheckedBinding);
        toggleButtonFactory.SetValue(ToggleButton.FocusableProperty, false);
        gridFactory.AppendChild(toggleButtonFactory);

        // ContentPresenter (displays selected item text)
        var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        presenterFactory.SetValue(ContentPresenter.IsHitTestVisibleProperty, false);
        presenterFactory.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(ComboBox.SelectionBoxItemProperty));
        presenterFactory.SetValue(ContentPresenter.ContentTemplateProperty, new TemplateBindingExtension(ComboBox.SelectionBoxItemTemplateProperty));
        presenterFactory.SetValue(ContentPresenter.ContentTemplateSelectorProperty, new TemplateBindingExtension(ComboBox.ItemTemplateSelectorProperty));
        presenterFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenterFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        presenterFactory.SetValue(ContentPresenter.MarginProperty, new Thickness(10, 3, 30, 3));
        gridFactory.AppendChild(presenterFactory);

        // Popup inside ComboBox Template
        var popupFactory = new FrameworkElementFactory(typeof(Popup));
        popupFactory.SetValue(Popup.PlacementProperty, PlacementMode.Bottom);
        popupFactory.SetValue(Popup.IsOpenProperty, new TemplateBindingExtension(ComboBox.IsDropDownOpenProperty));
        popupFactory.SetValue(Popup.AllowsTransparencyProperty, true);
        popupFactory.SetValue(Popup.FocusableProperty, false);
        popupFactory.SetValue(Popup.PopupAnimationProperty, PopupAnimation.Slide);

        var popBorder = new FrameworkElementFactory(typeof(Border));
        popBorder.SetValue(Border.BackgroundProperty, new DynamicResourceExtension("CardBgBrush"));
        popBorder.SetValue(Border.BorderBrushProperty, new DynamicResourceExtension("BorderBrush"));
        popBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        popBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
        popBorder.SetValue(Border.MaxHeightProperty, new TemplateBindingExtension(ComboBox.MaxDropDownHeightProperty));
        popBorder.SetValue(FrameworkElement.MinWidthProperty, new TemplateBindingExtension(ComboBox.ActualWidthProperty));

        var popScroll = new FrameworkElementFactory(typeof(ScrollViewer));
        popScroll.SetValue(ScrollViewer.CanContentScrollProperty, true);

        var popItems = new FrameworkElementFactory(typeof(ItemsPresenter));
        popScroll.AppendChild(popItems);
        popBorder.AppendChild(popScroll);
        popupFactory.AppendChild(popBorder);
        gridFactory.AppendChild(popupFactory);

        comboBoxTemplate.VisualTree = gridFactory;
        _formatComboBox.Template = comboBoxTemplate;

        // Add implicit style for ComboBoxItem inside the ComboBox's resources
        var itemStyle = new Style(typeof(ComboBoxItem));
        itemStyle.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, new DynamicResourceExtension("CardBgBrush")));
        itemStyle.Setters.Add(new Setter(ComboBoxItem.ForegroundProperty, new DynamicResourceExtension("TextWhiteBrush")));
        itemStyle.Setters.Add(new Setter(ComboBoxItem.PaddingProperty, new Thickness(8, 5, 8, 5)));
        itemStyle.Setters.Add(new Setter(ComboBoxItem.BorderThicknessProperty, new Thickness(0)));
        
        var highlightTrigger = new Trigger { Property = ComboBoxItem.IsHighlightedProperty, Value = true };
        highlightTrigger.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, new DynamicResourceExtension("AccentBrush")));
        highlightTrigger.Setters.Add(new Setter(ComboBoxItem.ForegroundProperty, new SolidColorBrush(Colors.White)));
        itemStyle.Triggers.Add(highlightTrigger);

        var selectedTrigger = new Trigger { Property = ComboBoxItem.IsSelectedProperty, Value = true };
        selectedTrigger.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, new DynamicResourceExtension("AccentBrush")));
        selectedTrigger.Setters.Add(new Setter(ComboBoxItem.ForegroundProperty, new SolidColorBrush(Colors.White)));
        itemStyle.Triggers.Add(selectedTrigger);

        _formatComboBox.Resources.Add(typeof(ComboBoxItem), itemStyle);
        _formatComboBox.Resources.Add(SystemColors.HighlightBrushKey, new DynamicResourceExtension("AccentBrush"));
        _formatComboBox.Resources.Add(SystemColors.HighlightTextBrushKey, new SolidColorBrush(Colors.White));

        _formatComboBox.Items.Add("JPG");
        _formatComboBox.Items.Add("PNG");
        _formatComboBox.Items.Add("WebP");
        _formatComboBox.Items.Add("HEIC");
        _formatComboBox.Items.Add("BMP");
        _formatComboBox.Items.Add("GIF");
        _formatComboBox.Items.Add("TIFF");
        _formatComboBox.Items.Add("ICO");
        _formatComboBox.Items.Add("PDF");
        _formatComboBox.SelectedIndex = 0;
        formatCard.Children.Add(_formatComboBox);
        rightPanel.Children.Add(CreateBorderContainer(formatCard));

        // Card 2: Destination Selection
        var destCard = CreateSettingsCard("DestHeader");
        _sameDirRadio = new RadioButton
        {
            IsChecked = true,
            Margin = new Thickness(0, 5, 0, 5)
        };
        _sameDirRadio.SetResourceReference(RadioButton.ForegroundProperty, "TextWhiteBrush");
        _sameDirRadio.Checked += (s, e) => OnDestinationRadioChanged();

        _customDirRadio = new RadioButton
        {
            Margin = new Thickness(0, 5, 0, 5)
        };
        _customDirRadio.SetResourceReference(RadioButton.ForegroundProperty, "TextWhiteBrush");
        _customDirRadio.Checked += (s, e) => OnDestinationRadioChanged();

        var destPickerPanel = new Grid { Margin = new Thickness(0, 5, 0, 5) };
        destPickerPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        destPickerPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _destTextBox = new TextBox
        {
            Padding = new Thickness(5),
            IsReadOnly = true,
            VerticalAlignment = VerticalAlignment.Center
        };
        _destTextBox.SetResourceReference(TextBox.BackgroundProperty, "InputBgBrush");
        _destTextBox.SetResourceReference(TextBox.ForegroundProperty, "TextWhiteBrush");
        _destTextBox.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
        Grid.SetColumn(_destTextBox, 0);
        destPickerPanel.Children.Add(_destTextBox);

        _browseBtn = new Button { Width = 30, Margin = new Thickness(5, 0, 0, 0) };
        StyleButton(_browseBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        _browseBtn.IsEnabled = false;
        _browseBtn.Click += OnBrowseFolderClicked;
        Grid.SetColumn(_browseBtn, 1);
        destPickerPanel.Children.Add(_browseBtn);

        destCard.Children.Add(_sameDirRadio);
        destCard.Children.Add(_customDirRadio);
        destCard.Children.Add(destPickerPanel);
        rightPanel.Children.Add(CreateBorderContainer(destCard));

        // Card 3: Convert Action & Overall Progress
        var convertCard = CreateSettingsCard("ConvertBtn");
        _convertBtn = new Button { Height = 42, Margin = new Thickness(0, 5, 0, 5) };
        StyleButton(_convertBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        _convertBtn.IsEnabled = false;
        _convertBtn.Click += OnConvertClicked;

        _openLogBtn = new Button { Height = 28, Margin = new Thickness(0, 5, 0, 5) };
        StyleButton(_openLogBtn, "ButtonGreyBgBrush", "ButtonGreyTextBrush", "ButtonGreyHoverBgBrush");
        _openLogBtn.Visibility = Visibility.Collapsed;
        _openLogBtn.Click += OnOpenLogClicked;

        _overallProgressText = new TextBlock
        {
            FontSize = 11,
            Margin = new Thickness(0, 10, 0, 2)
        };
        _overallProgressText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
        
        _overallProgressBar = new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Height = 14
        };
        _overallProgressBar.SetResourceReference(ProgressBar.BackgroundProperty, "InputBgBrush");
        _overallProgressBar.SetResourceReference(ProgressBar.ForegroundProperty, "AccentBrush");

        convertCard.Children.Add(_convertBtn);
        convertCard.Children.Add(_openLogBtn);
        convertCard.Children.Add(_overallProgressText);
        convertCard.Children.Add(_overallProgressBar);
        rightPanel.Children.Add(CreateBorderContainer(convertCard));

        Grid.SetColumn(rightPanel, 1);
        workspaceGrid.Children.Add(rightPanel);

        Content = rootGrid;
    }

    private void RefreshLocalizedTexts()
    {
        _addFilesBtn.Content = TryFindResource("AddFiles") as string ?? "Add Files...";
        _addFolderBtn.Content = TryFindResource("AddFolder") as string ?? "Add Folder...";
        _clearBtn.Content = TryFindResource("ClearList") as string ?? "Clear List";
        _sameDirRadio.Content = TryFindResource("SaveSource") as string ?? "Save in source directory";
        _customDirRadio.Content = TryFindResource("SaveCustom") as string ?? "Save in custom directory...";
        _convertBtn.Content = TryFindResource("ConvertBtn") as string ?? "CONVERT IMAGES";
        _openLogBtn.Content = TryFindResource("OpenLog") as string ?? "Open Error Log";
        _browseBtn.Content = TryFindResource("BrowseFolder") as string ?? "...";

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
        _filesCountText.Text = string.Format(template, _files.Count);
    }

    private void UpdateOverallProgressText()
    {
        if (_completedCount == 0 && _totalCount == 0)
        {
            _overallProgressText.Text = TryFindResource("ProgressIdle") as string ?? "Overall Progress: Idle";
        }
        else
        {
            string template = TryFindResource("ProgressOverall") as string ?? "Overall Progress: {0}% ({1}/{2})";
            double percent = _totalCount > 0 ? (double)_completedCount / _totalCount * 100 : 0;
            _overallProgressText.Text = string.Format(template, (int)percent, _completedCount, _totalCount);
        }
    }

    private void UpdateWatermarkVisibility()
    {
        _dragDropWatermark.Visibility = _files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static StackPanel CreateSettingsCard(string headerKey)
    {
        var panel = new StackPanel();
        var headerLabel = new TextBlock
        {
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 8)
        };
        headerLabel.SetResourceReference(TextBlock.TextProperty, headerKey);
        headerLabel.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        panel.Children.Add(headerLabel);
        return panel;
    }

    private static Border CreateBorderContainer(UIElement content)
    {
        var border = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 0, 10),
            Child = content
        };
        border.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        border.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        return border;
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

    private void OnDestinationRadioChanged()
    {
        if (_sameDirRadio.IsChecked == true)
        {
            _browseBtn.IsEnabled = false;
            _destTextBox.Text = TryFindResource("SaveSource") as string ?? "Save in source directory";
        }
        else
        {
            _browseBtn.IsEnabled = true;
            _destTextBox.Text = _customDestDir ?? ThemeAndLocaleManager.DefaultOutputDir;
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

            _fileListPanel.Children.Add(rowBorder);
            _fileRows[path] = new FileRowControls
            {
                StatusLabel = statusText,
                ProgressBar = rowProgress
            };
        }

        UpdateFilesCountText();
        _convertBtn.IsEnabled = _files.Count > 0;
        UpdateWatermarkVisibility();
    }

    private void OnClearClicked(object sender, RoutedEventArgs e)
    {
        _files.Clear();
        _fileRows.Clear();
        _fileListPanel.Children.Clear();
        UpdateFilesCountText();
        _convertBtn.IsEnabled = false;
        _overallProgressBar.Value = 0;
        UpdateOverallProgressText();
        _openLogBtn.Visibility = Visibility.Collapsed;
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
            _destTextBox.Text = _customDestDir;
        }
    }

    private async void OnConvertClicked(object sender, RoutedEventArgs e)
    {
        // 1. Validate destination
        string destinationDir;
        if (_sameDirRadio.IsChecked == true)
        {
            destinationDir = System.IO.Path.GetDirectoryName(_files[0]) ?? ThemeAndLocaleManager.DefaultOutputDir;
        }
        else
        {
            destinationDir = _customDestDir ?? ThemeAndLocaleManager.DefaultOutputDir;
        }

        // 2. Disable Controls
        SetControlsEnabledState(false);
        _openLogBtn.Visibility = Visibility.Collapsed;
        _errors.Clear();

        // 3. Reset status labels and progress bars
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
        _overallProgressBar.Value = 0;
        UpdateOverallProgressText();

        // Get format
        var formatChoice = _formatComboBox.SelectedItem.ToString();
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

        // 4. Run conversion in background task to keep UI responsive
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
                onFileError);
        });
    }

    private void UpdateOverallProgress()
    {
        double percent = _totalCount > 0 ? (double)_completedCount / _totalCount * 100 : 0;
        _overallProgressBar.Value = percent;
        UpdateOverallProgressText();

        if (_completedCount == _totalCount)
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
            _openLogBtn.Visibility = Visibility.Visible;
        }
    }

    private void WriteErrorsToLog()
    {
        try
        {
            using var writer = new StreamWriter("converter_errors.log", append: true);
            writer.WriteLine($"--- Conversion Batch started at {DateTime.Now} ---");
            foreach (var err in _errors)
            {
                writer.WriteLine($"File: {err.FilePath}");
                writer.WriteLine($"Error: {err.ErrorMessage}");
                writer.WriteLine();
            }
        }
        catch (Exception ex)
        {
            string logErr = TryFindResource("MsgWriteLogError") as string ?? "Failed to write to converter_errors.log: {0}";
            MessageBox.Show(string.Format(logErr, ex.Message), TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnOpenLogClicked(object sender, RoutedEventArgs e)
    {
        if (File.Exists("converter_errors.log"))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "converter_errors.log",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                string openErr = TryFindResource("MsgOpenLogError") as string ?? "Failed to open converter_errors.log: {0}";
                MessageBox.Show(string.Format(openErr, ex.Message), TryFindResource("MsgWarning") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void SetControlsEnabledState(bool isEnabled)
    {
        _addFilesBtn.IsEnabled = isEnabled;
        _addFolderBtn.IsEnabled = isEnabled;
        _clearBtn.IsEnabled = isEnabled;
        _formatComboBox.IsEnabled = isEnabled;
        _sameDirRadio.IsEnabled = isEnabled;
        _customDirRadio.IsEnabled = isEnabled;
        if (isEnabled && _customDirRadio.IsChecked == true)
        {
            _browseBtn.IsEnabled = true;
        }
        else
        {
            _browseBtn.IsEnabled = false;
        }
        _convertBtn.IsEnabled = isEnabled && _files.Count > 0;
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

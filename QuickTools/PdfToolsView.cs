using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace ImageConverter;

/// <summary>
/// A graphical WPF user control providing an interface for all PDF-related operations.
/// </summary>
public class PdfToolsView : UserControl
{
    public PdfToolsView()
    {
        InitializeView();
    }

    private void InitializeView()
    {
        SetResourceReference(BackgroundProperty, "WindowBgBrush");
        SetResourceReference(ForegroundProperty, "TextWhiteBrush");

        // Root layout
        var rootGrid = new Grid { Margin = new Thickness(10) };
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // View Title
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Tabs Workspace

        // Header Label
        var headerPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 15) };
        var titleText = new TextBlock
        {
            FontSize = 24,
            FontWeight = FontWeights.Bold
        };
        titleText.SetResourceReference(TextBlock.TextProperty, "PdfTitle");
        titleText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");

        var subtitleText = new TextBlock
        {
            FontSize = 11,
            Margin = new Thickness(2, 2, 0, 0)
        };
        subtitleText.SetResourceReference(TextBlock.TextProperty, "PdfSubtitle");
        subtitleText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");

        headerPanel.Children.Add(titleText);
        headerPanel.Children.Add(subtitleText);
        Grid.SetRow(headerPanel, 0);
        rootGrid.Children.Add(headerPanel);

        // TabControl Workspace
        var tabControl = new TabControl
        {
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 5, 0, 0)
        };
        tabControl.SetResourceReference(TabControl.BackgroundProperty, "CardBgBrush");
        tabControl.SetResourceReference(TabControl.BorderBrushProperty, "BorderBrush");

        // Style the TabControl items
        var tabItemStyle = new Style(typeof(TabItem));
        
        var template = new ControlTemplate(typeof(TabItem));
        
        var borderFactory = new FrameworkElementFactory(typeof(Border));
        borderFactory.Name = "TabBorder";
        borderFactory.SetValue(Border.BackgroundProperty, new DynamicResourceExtension("SidebarBgBrush"));
        borderFactory.SetValue(Border.BorderBrushProperty, new DynamicResourceExtension("BorderBrush"));
        borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(1, 1, 1, 0)); // top and sides border
        borderFactory.SetValue(Border.PaddingProperty, new Thickness(16, 8, 16, 8));
        borderFactory.SetValue(Border.MarginProperty, new Thickness(0, 0, 2, -1)); // overlap the content border slightly
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(3, 3, 0, 0));

        var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        presenterFactory.Name = "TabContent";
        presenterFactory.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        presenterFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenterFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        
        borderFactory.AppendChild(presenterFactory);
        template.VisualTree = borderFactory;

        // Triggers for Selection, Hover
        
        // 1. Hover Trigger (when not selected)
        var hoverTrigger = new MultiTrigger();
        hoverTrigger.Conditions.Add(new Condition { Property = UIElement.IsMouseOverProperty, Value = true });
        hoverTrigger.Conditions.Add(new Condition { Property = TabItem.IsSelectedProperty, Value = false });
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("ButtonHoverBgBrush"), "TabBorder"));
        hoverTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("BorderBrush"), "TabBorder"));
        hoverTrigger.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("TextWhiteBrush")));
        template.Triggers.Add(hoverTrigger);

        // 2. Selected Trigger
        var selectedTrigger = new Trigger { Property = TabItem.IsSelectedProperty, Value = true };
        selectedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("CardBgBrush"), "TabBorder"));
        selectedTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("AccentBrush"), "TabBorder"));
        selectedTrigger.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1, 3, 1, 0), "TabBorder"));
        selectedTrigger.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("AccentBrush")));
        selectedTrigger.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
        template.Triggers.Add(selectedTrigger);

        // Default inactive setters
        tabItemStyle.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("TextGreyBrush")));
        tabItemStyle.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension("SidebarBgBrush")));
        tabItemStyle.Setters.Add(new Setter(Control.TemplateProperty, template));

        tabControl.Resources.Add(typeof(TabItem), tabItemStyle);

        // Tab Items
        tabControl.Items.Add(CreateTabItem("TabMerge", CreateMergeTabContent()));
        tabControl.Items.Add(CreateTabItem("TabExtract", CreateExtractTabContent()));
        tabControl.Items.Add(CreateTabItem("TabInsert", CreateInsertTabContent()));
        tabControl.Items.Add(CreateTabItem("TabEncrypt", CreateEncryptTabContent()));
        tabControl.Items.Add(CreateTabItem("TabImagesToPdf", CreateImagesToPdfTabContent()));
        tabControl.Items.Add(CreateTabItem("TabRotatePdf", CreateRotatePdfTabContent()));

        Grid.SetRow(tabControl, 1);
        rootGrid.Children.Add(tabControl);

        Content = rootGrid;
    }

    private static TabItem CreateTabItem(string headerKey, UIElement content)
    {
        var item = new TabItem
        {
            Content = content
        };
        item.SetResourceReference(HeaderedContentControl.HeaderProperty, headerKey);
        return item;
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

    private static Border CreateControlContainer(UIElement content)
    {
        var border = new Border
        {
            Padding = new Thickness(15),
            Child = content
        };
        border.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        return border;
    }

    private static void StyleListBox(ListBox listBox)
    {
        listBox.SetResourceReference(ListBox.BackgroundProperty, "InputBgBrush");
        listBox.SetResourceReference(ListBox.ForegroundProperty, "TextWhiteBrush");
        listBox.SetResourceReference(ListBox.BorderBrushProperty, "BorderBrush");

        var itemStyle = new Style(typeof(ListBoxItem));
        
        var template = new ControlTemplate(typeof(ListBoxItem));
        var borderFactory = new FrameworkElementFactory(typeof(Border)) { Name = "ItemBorder" };
        borderFactory.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
        borderFactory.SetValue(Border.BorderBrushProperty, new DynamicResourceExtension("BorderBrush"));
        borderFactory.SetValue(Border.PaddingProperty, new Thickness(8, 6, 8, 6));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));

        var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        borderFactory.AppendChild(presenterFactory);
        template.VisualTree = borderFactory;

        // Hover Trigger
        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("ButtonHoverBgBrush"), "ItemBorder"));
        template.Triggers.Add(hoverTrigger);

        // Selected Trigger
        var selectedTrigger = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selectedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("AccentBrush"), "ItemBorder"));
        selectedTrigger.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        template.Triggers.Add(selectedTrigger);

        itemStyle.Setters.Add(new Setter(Control.TemplateProperty, template));
        listBox.ItemContainerStyle = itemStyle;
    }

    private static Grid CreateFileRow(string labelKey, TextBox textBox, Button browseBtn)
    {
        var grid = new Grid { Margin = new Thickness(0, 5, 0, 15) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var textLabel = new TextBlock
        {
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 4)
        };
        textLabel.SetResourceReference(TextBlock.TextProperty, labelKey);
        textLabel.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        Grid.SetRow(textLabel, 0);
        grid.Children.Add(textLabel);

        var innerGrid = new Grid();
        innerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        innerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        textBox.SetResourceReference(TextBox.BackgroundProperty, "InputBgBrush");
        textBox.SetResourceReference(TextBox.ForegroundProperty, "TextWhiteBrush");
        textBox.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
        textBox.Padding = new Thickness(5);
        textBox.IsReadOnly = true;
        Grid.SetColumn(textBox, 0);
        innerGrid.Children.Add(textBox);

        StyleButton(browseBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        browseBtn.Width = 80;
        browseBtn.Margin = new Thickness(5, 0, 0, 0);
        Grid.SetColumn(browseBtn, 1);
        innerGrid.Children.Add(browseBtn);

        Grid.SetRow(innerGrid, 1);
        grid.Children.Add(innerGrid);

        return grid;
    }

    private static Grid CreateInputRow(string labelKey, Control inputElement)
    {
        var grid = new Grid { Margin = new Thickness(0, 5, 0, 15) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var textLabel = new TextBlock
        {
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 4)
        };
        textLabel.SetResourceReference(TextBlock.TextProperty, labelKey);
        textLabel.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        Grid.SetRow(textLabel, 0);
        grid.Children.Add(textLabel);

        inputElement.SetResourceReference(Control.BackgroundProperty, "InputBgBrush");
        inputElement.SetResourceReference(Control.ForegroundProperty, "TextWhiteBrush");
        inputElement.SetResourceReference(Control.BorderBrushProperty, "BorderBrush");
        inputElement.Padding = new Thickness(5);
        Grid.SetRow(inputElement, 1);
        grid.Children.Add(inputElement);

        return grid;
    }

    #region Tab 1: Merge PDFs

    private ListBox _mergeListBox = null!;
    private readonly List<string> _mergeFiles = new();
    private TextBox _mergeDestTextBox = null!;
    private TextBlock _mergeDragDropWatermark = null!;

    private UIElement CreateMergeTabContent()
    {
        var mainGrid = new Grid { Margin = new Thickness(10) };
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Workspace
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Destination Path
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Merge Button

        // Workspace: List (Left) & Controls (Right)
        var workspaceGrid = new Grid();
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120, GridUnitType.Pixel) });

        _mergeListBox = new ListBox
        {
            AllowDrop = true
        };
        StyleListBox(_mergeListBox);
        _mergeListBox.DragOver += OnPdfDragOver;
        _mergeListBox.Drop += OnMergeListDrop;

        var mergeListGrid = new Grid { Margin = new Thickness(0, 0, 10, 10) };
        mergeListGrid.Children.Add(_mergeListBox);

        _mergeDragDropWatermark = new TextBlock
        {
            FontSize = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.4,
            IsHitTestVisible = false
        };
        _mergeDragDropWatermark.SetResourceReference(TextBlock.TextProperty, "DragDropPrompt");
        _mergeDragDropWatermark.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
        mergeListGrid.Children.Add(_mergeDragDropWatermark);

        Grid.SetColumn(mergeListGrid, 0);
        workspaceGrid.Children.Add(mergeListGrid);

        var buttonsPanel = new StackPanel();
        var addBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(addBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        addBtn.SetResourceReference(Button.ContentProperty, "PdfMergeAdd");
        addBtn.Click += OnMergeAddClicked;

        var removeBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(removeBtn, "ButtonRedBgBrush", "ButtonRedTextBrush", "ButtonRedHoverBgBrush");
        removeBtn.SetResourceReference(Button.ContentProperty, "PdfMergeRemove");
        removeBtn.Click += OnMergeRemoveClicked;

        var moveUpBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(moveUpBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        moveUpBtn.SetResourceReference(Button.ContentProperty, "PdfMergeUp");
        moveUpBtn.Click += OnMergeMoveUpClicked;

        var moveDownBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(moveDownBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        moveDownBtn.SetResourceReference(Button.ContentProperty, "PdfMergeDown");
        moveDownBtn.Click += OnMergeMoveDownClicked;

        var clearBtn = new Button();
        StyleButton(clearBtn, "ButtonGreyBgBrush", "ButtonGreyTextBrush", "ButtonGreyHoverBgBrush");
        clearBtn.SetResourceReference(Button.ContentProperty, "PdfMergeClear");
        clearBtn.Click += (s, e) => { _mergeFiles.Clear(); UpdateMergeList(); };

        buttonsPanel.Children.Add(addBtn);
        buttonsPanel.Children.Add(removeBtn);
        buttonsPanel.Children.Add(moveUpBtn);
        buttonsPanel.Children.Add(moveDownBtn);
        buttonsPanel.Children.Add(clearBtn);
        Grid.SetColumn(buttonsPanel, 1);
        workspaceGrid.Children.Add(buttonsPanel);

        Grid.SetRow(workspaceGrid, 0);
        mainGrid.Children.Add(workspaceGrid);

        // Destination Path Selection
        _mergeDestTextBox = new TextBox { Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, "merged.pdf") };
        var destBrowseBtn = new Button();
        destBrowseBtn.SetResourceReference(Button.ContentProperty, "PdfMergeSaveAs");
        destBrowseBtn.Click += OnMergeSaveAsClicked;
        var destRow = CreateFileRow("PdfMergeDest", _mergeDestTextBox, destBrowseBtn);
        Grid.SetRow(destRow, 1);
        mainGrid.Children.Add(destRow);

        // Large Action Button
        var mergeBtn = new Button { Height = 40, Margin = new Thickness(0, 5, 0, 0) };
        StyleButton(mergeBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        mergeBtn.SetResourceReference(Button.ContentProperty, "PdfMergeBtn");
        mergeBtn.Click += OnMergeExecuteClicked;
        Grid.SetRow(mergeBtn, 2);
        mainGrid.Children.Add(mergeBtn);

        return CreateControlContainer(mainGrid);
    }

    private void OnMergeAddClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "PDF Documents|*.pdf"
        };
        if (dlg.ShowDialog() == true)
        {
            foreach (var file in dlg.FileNames)
            {
                if (!_mergeFiles.Contains(file))
                {
                    _mergeFiles.Add(file);
                }
            }
            UpdateMergeList();
        }
    }

    private void OnMergeRemoveClicked(object sender, RoutedEventArgs e)
    {
        var selectedIdx = _mergeListBox.SelectedIndex;
        if (selectedIdx >= 0 && selectedIdx < _mergeFiles.Count)
        {
            _mergeFiles.RemoveAt(selectedIdx);
            UpdateMergeList();
            if (_mergeFiles.Count > 0)
            {
                _mergeListBox.SelectedIndex = Math.Min(selectedIdx, _mergeFiles.Count - 1);
            }
        }
    }

    private void OnMergeMoveUpClicked(object sender, RoutedEventArgs e)
    {
        var idx = _mergeListBox.SelectedIndex;
        if (idx > 0 && idx < _mergeFiles.Count)
        {
            var temp = _mergeFiles[idx];
            _mergeFiles[idx] = _mergeFiles[idx - 1];
            _mergeFiles[idx - 1] = temp;
            UpdateMergeList();
            _mergeListBox.SelectedIndex = idx - 1;
        }
    }

    private void OnMergeMoveDownClicked(object sender, RoutedEventArgs e)
    {
        var idx = _mergeListBox.SelectedIndex;
        if (idx >= 0 && idx < _mergeFiles.Count - 1)
        {
            var temp = _mergeFiles[idx];
            _mergeFiles[idx] = _mergeFiles[idx + 1];
            _mergeFiles[idx + 1] = temp;
            UpdateMergeList();
            _mergeListBox.SelectedIndex = idx + 1;
        }
    }

    private void UpdateMergeList()
    {
        _mergeListBox.Items.Clear();
        foreach (var file in _mergeFiles)
        {
            var rowGrid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Filename
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100, GridUnitType.Pixel) }); // Size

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

            string sizeStr = "Unknown";
            try
            {
                var fi = new FileInfo(file);
                double len = fi.Length;
                sizeStr = len > 1024 * 1024 ? $"{(len / (1024 * 1024)):F1} MB" : $"{(len / 1024):F0} KB";
            }
            catch { }

            var sizeText = new TextBlock
            {
                Text = sizeStr,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = System.Windows.TextAlignment.Right,
                Margin = new Thickness(5, 0, 10, 0),
                Opacity = 0.6
            };
            Grid.SetColumn(sizeText, 1);
            rowGrid.Children.Add(sizeText);

            _mergeListBox.Items.Add(rowGrid);
        }
        _mergeDragDropWatermark.Visibility = _mergeFiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnMergeSaveAsClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "PDF Documents|*.pdf",
            DefaultExt = "pdf"
        };
        if (dlg.ShowDialog() == true)
        {
            _mergeDestTextBox.Text = dlg.FileName;
        }
    }

    private void OnMergeExecuteClicked(object sender, RoutedEventArgs e)
    {
        if (_mergeFiles.Count < 2)
        {
            string warnMsg = TryFindResource("PdfMsgAddMerge") as string ?? "Please add at least 2 PDF files to merge.";
            MessageBox.Show(warnMsg, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string dest = _mergeDestTextBox.Text;
        if (string.IsNullOrWhiteSpace(dest))
        {
            string saveMsg = TryFindResource("PdfMsgSelectSave") as string ?? "Please select where to save the merged PDF document.";
            MessageBox.Show(saveMsg, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            PdfEngine.MergeFiles(_mergeFiles, dest);
            string successMsg = TryFindResource("PdfMsgMergeSuccess") as string ?? "PDF files merged successfully!";
            MessageBox.Show(successMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgMergeFailed") as string ?? "Failed to merge PDF files: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Tab 2: Extract Pages

    private TextBox _extractSourceTxt = null!;
    private TextBox _extractDestTxt = null!;
    private TextBox _extractRangeTxt = null!;

    private UIElement CreateExtractTabContent()
    {
        var mainPanel = new StackPanel { Margin = new Thickness(10) };

        // Source PDF
        _extractSourceTxt = new TextBox();
        var srcBrowseBtn = new Button();
        srcBrowseBtn.SetResourceReference(Button.ContentProperty, "BrowseFolder");
        srcBrowseBtn.Click += (s, e) =>
        {
            var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
            if (dlg.ShowDialog() == true)
            {
                _extractSourceTxt.Text = dlg.FileName;
                _extractDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_extracted.pdf");
            }
        };
        mainPanel.Children.Add(CreateFileRow("PdfExtractSource", _extractSourceTxt, srcBrowseBtn));

        // Page Range Input
        _extractRangeTxt = new TextBox { Margin = new Thickness(0, 2, 0, 2) };
        var rangeRow = CreateInputRow("PdfExtractRange", _extractRangeTxt);
        mainPanel.Children.Add(rangeRow);

        // Destination PDF
        _extractDestTxt = new TextBox { Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, "extracted.pdf") };
        var destBrowseBtn = new Button();
        destBrowseBtn.SetResourceReference(Button.ContentProperty, "PdfMergeSaveAs");
        destBrowseBtn.Click += (s, e) =>
        {
            var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
            if (dlg.ShowDialog() == true)
            {
                _extractDestTxt.Text = dlg.FileName;
            }
        };
        mainPanel.Children.Add(CreateFileRow("PdfExtractDest", _extractDestTxt, destBrowseBtn));

        // Action Button
        var actionBtn = new Button { Height = 40, Margin = new Thickness(0, 10, 0, 0) };
        StyleButton(actionBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        actionBtn.SetResourceReference(Button.ContentProperty, "PdfExtractBtn");
        actionBtn.Click += OnExtractExecuteClicked;
        mainPanel.Children.Add(actionBtn);

        var container = CreateControlContainer(mainPanel);
        container.AllowDrop = true;
        container.DragOver += OnPdfDragOver;
        container.Drop += OnExtractDrop;
        return container;
    }

    private void OnExtractExecuteClicked(object sender, RoutedEventArgs e)
    {
        string src = _extractSourceTxt.Text;
        string dest = _extractDestTxt.Text;
        string range = _extractRangeTxt.Text;

        if (string.IsNullOrWhiteSpace(src) || !File.Exists(src))
        {
            string failSrc = TryFindResource("PdfMsgSelectSource") as string ?? "Please select a valid source PDF file.";
            MessageBox.Show(failSrc, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(range))
        {
            string failRange = TryFindResource("PdfMsgSelectRange") as string ?? "Please specify the page range to extract (e.g. 1-3, 5).";
            MessageBox.Show(failRange, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(dest))
        {
            string failDest = TryFindResource("PdfMsgSelectDest") as string ?? "Please select a destination path.";
            MessageBox.Show(failDest, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            PdfEngine.ExtractPages(src, dest, range);
            string okMsg = TryFindResource("PdfMsgExtractSuccess") as string ?? "Pages extracted successfully!";
            MessageBox.Show(okMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgExtractFailed") as string ?? "Failed to extract pages: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Tab 3: Insert Blank Page

    private TextBox _insertSourceTxt = null!;
    private TextBox _insertDestTxt = null!;
    private TextBox _insertAfterTxt = null!;

    private UIElement CreateInsertTabContent()
    {
        var mainPanel = new StackPanel { Margin = new Thickness(10) };

        // Source PDF
        _insertSourceTxt = new TextBox();
        var srcBrowseBtn = new Button();
        srcBrowseBtn.SetResourceReference(Button.ContentProperty, "BrowseFolder");
        srcBrowseBtn.Click += (s, e) =>
        {
            var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
            if (dlg.ShowDialog() == true)
            {
                _insertSourceTxt.Text = dlg.FileName;
                _insertDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_modified.pdf");
            }
        };
        mainPanel.Children.Add(CreateFileRow("PdfInsertSource", _insertSourceTxt, srcBrowseBtn));

        // After Page Number Input
        _insertAfterTxt = new TextBox { Margin = new Thickness(0, 2, 0, 2) };
        var afterRow = CreateInputRow("PdfInsertAfter", _insertAfterTxt);
        mainPanel.Children.Add(afterRow);

        // Destination PDF
        _insertDestTxt = new TextBox { Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, "modified.pdf") };
        var destBrowseBtn = new Button();
        destBrowseBtn.SetResourceReference(Button.ContentProperty, "PdfMergeSaveAs");
        destBrowseBtn.Click += (s, e) =>
        {
            var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
            if (dlg.ShowDialog() == true)
            {
                _insertDestTxt.Text = dlg.FileName;
            }
        };
        mainPanel.Children.Add(CreateFileRow("PdfInsertDest", _insertDestTxt, destBrowseBtn));

        // Action Button
        var actionBtn = new Button { Height = 40, Margin = new Thickness(0, 10, 0, 0) };
        StyleButton(actionBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        actionBtn.SetResourceReference(Button.ContentProperty, "PdfInsertBtn");
        actionBtn.Click += OnInsertExecuteClicked;
        mainPanel.Children.Add(actionBtn);

        var container = CreateControlContainer(mainPanel);
        container.AllowDrop = true;
        container.DragOver += OnPdfDragOver;
        container.Drop += OnInsertDrop;
        return container;
    }

    private void OnInsertExecuteClicked(object sender, RoutedEventArgs e)
    {
        string src = _insertSourceTxt.Text;
        string dest = _insertDestTxt.Text;
        string afterStr = _insertAfterTxt.Text;

        if (string.IsNullOrWhiteSpace(src) || !File.Exists(src))
        {
            string failSrc = TryFindResource("PdfMsgSelectSource") as string ?? "Please select a valid source PDF file.";
            MessageBox.Show(failSrc, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(afterStr, out int afterPage) || afterPage < 0)
        {
            string invalidPage = TryFindResource("PdfMsgInvalidPageNum") as string ?? "Please enter a valid page number (0 or greater).";
            MessageBox.Show(invalidPage, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(dest))
        {
            string failDest = TryFindResource("PdfMsgSelectDest") as string ?? "Please select a destination path.";
            MessageBox.Show(failDest, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            PdfEngine.InsertBlankPage(src, dest, afterPage);
            string okMsg = TryFindResource("PdfMsgInsertSuccess") as string ?? "Blank page inserted successfully!";
            MessageBox.Show(okMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgInsertFailed") as string ?? "Failed to insert page: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Tab 4: Password & Encryption

    private ListBox _encryptListBox = null!;
    private readonly List<string> _encryptFiles = new();
    private TextBox _encryptDestDirTxt = null!;
    private PasswordBox _userPasswordBox = null!;
    private PasswordBox _ownerPasswordBox = null!;
    private TextBlock _encryptDragDropWatermark = null!;

    // Password Generator fields
    private Slider _genLengthSlider = null!;
    private TextBlock _genLengthLabel = null!;
    private CheckBox _genUpperCheck = null!;
    private CheckBox _genLowerCheck = null!;
    private CheckBox _genNumbersCheck = null!;
    private CheckBox _genSymbolsCheck = null!;
    private TextBox _generatedPasswordTxt = null!;

    private UIElement CreateEncryptTabContent()
    {
        var mainGrid = new Grid { Margin = new Thickness(10) };
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Workspace
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Dest path
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Encrypt button

        // Row 0: Split workspace grid (Left / Right)
        var workspaceGrid = new Grid();
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(15, GridUnitType.Pixel) }); // Spacing
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });

        // --- LEFT COLUMN: File List Panel ---
        var fileListGrid = new Grid();
        fileListGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fileListGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120, GridUnitType.Pixel) });

        _encryptListBox = new ListBox
        {
            AllowDrop = true
        };
        StyleListBox(_encryptListBox);
        _encryptListBox.DragOver += OnPdfDragOver;
        _encryptListBox.Drop += OnEncryptContainerDrop;

        var encryptListWrapper = new Grid { Margin = new Thickness(0, 0, 10, 0) };
        encryptListWrapper.Children.Add(_encryptListBox);

        _encryptDragDropWatermark = new TextBlock
        {
            FontSize = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.4,
            IsHitTestVisible = false
        };
        _encryptDragDropWatermark.SetResourceReference(TextBlock.TextProperty, "DragDropPrompt");
        _encryptDragDropWatermark.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");
        encryptListWrapper.Children.Add(_encryptDragDropWatermark);
        Grid.SetColumn(encryptListWrapper, 0);
        fileListGrid.Children.Add(encryptListWrapper);

        // Buttons StackPanel on the right of the list box
        var buttonsPanel = new StackPanel();
        
        var addBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(addBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        addBtn.SetResourceReference(Button.ContentProperty, "PdfMergeAdd");
        addBtn.Click += OnEncryptAddClicked;

        var removeBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(removeBtn, "ButtonRedBgBrush", "ButtonRedTextBrush", "ButtonRedHoverBgBrush");
        removeBtn.SetResourceReference(Button.ContentProperty, "PdfMergeRemove");
        removeBtn.Click += OnEncryptRemoveClicked;

        var moveUpBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(moveUpBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        moveUpBtn.SetResourceReference(Button.ContentProperty, "PdfMergeUp");
        moveUpBtn.Click += OnEncryptMoveUpClicked;

        var moveDownBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(moveDownBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        moveDownBtn.SetResourceReference(Button.ContentProperty, "PdfMergeDown");
        moveDownBtn.Click += OnEncryptMoveDownClicked;

        var clearBtn = new Button();
        StyleButton(clearBtn, "ButtonGreyBgBrush", "ButtonGreyTextBrush", "ButtonGreyHoverBgBrush");
        clearBtn.SetResourceReference(Button.ContentProperty, "PdfMergeClear");
        clearBtn.Click += (s, e) => { _encryptFiles.Clear(); UpdateEncryptList(); };

        buttonsPanel.Children.Add(addBtn);
        buttonsPanel.Children.Add(removeBtn);
        buttonsPanel.Children.Add(moveUpBtn);
        buttonsPanel.Children.Add(moveDownBtn);
        buttonsPanel.Children.Add(clearBtn);
        Grid.SetColumn(buttonsPanel, 1);
        fileListGrid.Children.Add(buttonsPanel);

        Grid.SetColumn(fileListGrid, 0);
        workspaceGrid.Children.Add(fileListGrid);

        // --- RIGHT COLUMN: Passwords & Password Generator Panel (Scrollable) ---
        var settingsScrollView = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var settingsStackPanel = new StackPanel();

        // 1. Passwords Card
        var pwPanel = new StackPanel();
        var pwGrid = new Grid();
        pwGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pwGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10, GridUnitType.Pixel) });
        pwGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _userPasswordBox = new PasswordBox();
        var userRow = CreateInputRow("PdfEncryptUser", _userPasswordBox);
        Grid.SetColumn(userRow, 0);
        pwGrid.Children.Add(userRow);

        _ownerPasswordBox = new PasswordBox();
        var ownerRow = CreateInputRow("PdfEncryptOwner", _ownerPasswordBox);
        Grid.SetColumn(ownerRow, 2);
        pwGrid.Children.Add(ownerRow);
        pwPanel.Children.Add(pwGrid);
        
        var passwordsCard = CreateControlContainer(pwPanel);
        passwordsCard.Margin = new Thickness(0, 0, 0, 10);
        settingsStackPanel.Children.Add(passwordsCard);

        // 2. Password Generator Card
        var genPanel = new StackPanel();

        var genHeader = new TextBlock
        {
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 10)
        };
        genHeader.SetResourceReference(TextBlock.TextProperty, "PdfGeneratorTitle");
        genHeader.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        genPanel.Children.Add(genHeader);

        // Length Slider Row
        var lengthGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        lengthGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        lengthGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _genLengthLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        _genLengthLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextWhiteBrush");
        Grid.SetColumn(_genLengthLabel, 0);
        lengthGrid.Children.Add(_genLengthLabel);

        _genLengthSlider = new Slider
        {
            Minimum = 6,
            Maximum = 32,
            Value = 12,
            IsSnapToTickEnabled = true,
            TickFrequency = 1,
            Width = 130,
            VerticalAlignment = VerticalAlignment.Center
        };
        _genLengthSlider.ValueChanged += (s, e) =>
        {
            _genLengthLabel.Text = string.Format(TryFindResource("PdfGenLength") as string ?? "Password length: {0}", (int)_genLengthSlider.Value);
        };
        _genLengthLabel.Text = string.Format(TryFindResource("PdfGenLength") as string ?? "Password length: {0}", 12);
        Grid.SetColumn(_genLengthSlider, 1);
        lengthGrid.Children.Add(_genLengthSlider);

        genPanel.Children.Add(lengthGrid);

        // Checkboxes Grid (2x2)
        var checksGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        checksGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        checksGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        checksGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        checksGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _genUpperCheck = new CheckBox { IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        _genUpperCheck.SetResourceReference(CheckBox.ContentProperty, "PdfGenUpper");
        _genUpperCheck.SetResourceReference(CheckBox.ForegroundProperty, "TextWhiteBrush");
        Grid.SetRow(_genUpperCheck, 0);
        Grid.SetColumn(_genUpperCheck, 0);
        checksGrid.Children.Add(_genUpperCheck);

        _genLowerCheck = new CheckBox { IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        _genLowerCheck.SetResourceReference(CheckBox.ContentProperty, "PdfGenLower");
        _genLowerCheck.SetResourceReference(CheckBox.ForegroundProperty, "TextWhiteBrush");
        Grid.SetRow(_genLowerCheck, 0);
        Grid.SetColumn(_genLowerCheck, 1);
        checksGrid.Children.Add(_genLowerCheck);

        _genNumbersCheck = new CheckBox { IsChecked = true, Margin = new Thickness(0, 2, 0, 2) };
        _genNumbersCheck.SetResourceReference(CheckBox.ContentProperty, "PdfGenNumbers");
        _genNumbersCheck.SetResourceReference(CheckBox.ForegroundProperty, "TextWhiteBrush");
        Grid.SetRow(_genNumbersCheck, 1);
        Grid.SetColumn(_genNumbersCheck, 0);
        checksGrid.Children.Add(_genNumbersCheck);

        _genSymbolsCheck = new CheckBox { IsChecked = false, Margin = new Thickness(0, 2, 0, 2) };
        _genSymbolsCheck.SetResourceReference(CheckBox.ContentProperty, "PdfGenSymbols");
        _genSymbolsCheck.SetResourceReference(CheckBox.ForegroundProperty, "TextWhiteBrush");
        Grid.SetRow(_genSymbolsCheck, 1);
        Grid.SetColumn(_genSymbolsCheck, 1);
        checksGrid.Children.Add(_genSymbolsCheck);

        genPanel.Children.Add(checksGrid);

        // Generated Password Box
        _generatedPasswordTxt = new TextBox
        {
            Padding = new Thickness(5),
            IsReadOnly = true,
            Margin = new Thickness(0, 0, 0, 8)
        };
        _generatedPasswordTxt.SetResourceReference(TextBox.BackgroundProperty, "InputBgBrush");
        _generatedPasswordTxt.SetResourceReference(TextBox.ForegroundProperty, "TextWhiteBrush");
        _generatedPasswordTxt.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
        genPanel.Children.Add(_generatedPasswordTxt);

        // Buttons Grid
        var genButtonsGrid = new Grid();
        genButtonsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        genButtonsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        genButtonsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        genButtonsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10, GridUnitType.Pixel) });
        genButtonsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var genBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(genBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        genBtn.SetResourceReference(Button.ContentProperty, "PdfGenBtn");
        genBtn.Click += OnGeneratePasswordClicked;
        Grid.SetRow(genBtn, 0);
        Grid.SetColumn(genBtn, 0);
        genButtonsGrid.Children.Add(genBtn);

        var copyBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(copyBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        copyBtn.SetResourceReference(Button.ContentProperty, "PdfGenCopy");
        copyBtn.Click += OnCopyPasswordClicked;
        Grid.SetRow(copyBtn, 0);
        Grid.SetColumn(copyBtn, 2);
        genButtonsGrid.Children.Add(copyBtn);

        var useAsUserBtn = new Button();
        StyleButton(useAsUserBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        useAsUserBtn.SetResourceReference(Button.ContentProperty, "PdfGenApplyUser");
        useAsUserBtn.Click += (s, e) => { _userPasswordBox.Password = _generatedPasswordTxt.Text; };
        Grid.SetRow(useAsUserBtn, 1);
        Grid.SetColumn(useAsUserBtn, 0);
        genButtonsGrid.Children.Add(useAsUserBtn);

        var useAsOwnerBtn = new Button();
        StyleButton(useAsOwnerBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        useAsOwnerBtn.SetResourceReference(Button.ContentProperty, "PdfGenApplyOwner");
        useAsOwnerBtn.Click += (s, e) => { _ownerPasswordBox.Password = _generatedPasswordTxt.Text; };
        Grid.SetRow(useAsOwnerBtn, 1);
        Grid.SetColumn(useAsOwnerBtn, 2);
        genButtonsGrid.Children.Add(useAsOwnerBtn);

        genPanel.Children.Add(genButtonsGrid);

        var generatorCard = CreateControlContainer(genPanel);
        settingsStackPanel.Children.Add(generatorCard);

        settingsScrollView.Content = settingsStackPanel;
        Grid.SetColumn(settingsScrollView, 2);
        workspaceGrid.Children.Add(settingsScrollView);

        Grid.SetRow(workspaceGrid, 0);
        mainGrid.Children.Add(workspaceGrid);

        // --- ROW 1: Destination Folder Row ---
        _encryptDestDirTxt = new TextBox { Text = ThemeAndLocaleManager.DefaultOutputDir };
        var destBrowseBtn = new Button();
        destBrowseBtn.SetResourceReference(Button.ContentProperty, "BrowseFolder");
        destBrowseBtn.Click += OnEncryptBrowseDestClicked;
        var destRow = CreateFileRow("PdfEncryptDestDir", _encryptDestDirTxt, destBrowseBtn);
        Grid.SetRow(destRow, 1);
        mainGrid.Children.Add(destRow);

        // --- ROW 2: Large Action Button ---
        var actionBtn = new Button { Height = 40, Margin = new Thickness(0, 10, 0, 0) };
        StyleButton(actionBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        actionBtn.SetResourceReference(Button.ContentProperty, "PdfEncryptBtnMulti");
        actionBtn.Click += OnEncryptExecuteClicked;
        Grid.SetRow(actionBtn, 2);
        mainGrid.Children.Add(actionBtn);

        var finalContainer = CreateControlContainer(mainGrid);
        return finalContainer;
    }

    private void OnEncryptAddClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "PDF Documents|*.pdf"
        };
        if (dlg.ShowDialog() == true)
        {
            foreach (var file in dlg.FileNames)
            {
                if (!_encryptFiles.Contains(file))
                {
                    _encryptFiles.Add(file);
                }
            }
            UpdateEncryptList();
        }
    }

    private void OnEncryptRemoveClicked(object sender, RoutedEventArgs e)
    {
        var selectedIdx = _encryptListBox.SelectedIndex;
        if (selectedIdx >= 0 && selectedIdx < _encryptFiles.Count)
        {
            _encryptFiles.RemoveAt(selectedIdx);
            UpdateEncryptList();
            if (_encryptFiles.Count > 0)
            {
                _encryptListBox.SelectedIndex = Math.Min(selectedIdx, _encryptFiles.Count - 1);
            }
        }
    }

    private void OnEncryptMoveUpClicked(object sender, RoutedEventArgs e)
    {
        var idx = _encryptListBox.SelectedIndex;
        if (idx > 0 && idx < _encryptFiles.Count)
        {
            var temp = _encryptFiles[idx];
            _encryptFiles[idx] = _encryptFiles[idx - 1];
            _encryptFiles[idx - 1] = temp;
            UpdateEncryptList();
            _encryptListBox.SelectedIndex = idx - 1;
        }
    }

    private void OnEncryptMoveDownClicked(object sender, RoutedEventArgs e)
    {
        var idx = _encryptListBox.SelectedIndex;
        if (idx >= 0 && idx < _encryptFiles.Count - 1)
        {
            var temp = _encryptFiles[idx];
            _encryptFiles[idx] = _encryptFiles[idx + 1];
            _encryptFiles[idx + 1] = temp;
            UpdateEncryptList();
            _encryptListBox.SelectedIndex = idx + 1;
        }
    }

    private void OnEncryptBrowseDestClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Select Destination Directory"
        };
        if (dlg.ShowDialog() == true)
        {
            _encryptDestDirTxt.Text = dlg.FolderName;
        }
    }

    private void UpdateEncryptList()
    {
        _encryptListBox.Items.Clear();
        foreach (var file in _encryptFiles)
        {
            var rowGrid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Filename
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100, GridUnitType.Pixel) }); // Size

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

            string sizeStr = "Unknown";
            try
            {
                var fi = new FileInfo(file);
                double len = fi.Length;
                sizeStr = len > 1024 * 1024 ? $"{(len / (1024 * 1024)):F1} MB" : $"{(len / 1024):F0} KB";
            }
            catch { }

            var sizeText = new TextBlock
            {
                Text = sizeStr,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = System.Windows.TextAlignment.Right,
                Margin = new Thickness(5, 0, 10, 0),
                Opacity = 0.6
            };
            Grid.SetColumn(sizeText, 1);
            rowGrid.Children.Add(sizeText);

            _encryptListBox.Items.Add(rowGrid);
        }
        _encryptDragDropWatermark.Visibility = _encryptFiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnGeneratePasswordClicked(object sender, RoutedEventArgs e)
    {
        int len = (int)_genLengthSlider.Value;
        bool upper = _genUpperCheck.IsChecked == true;
        bool lower = _genLowerCheck.IsChecked == true;
        bool numbers = _genNumbersCheck.IsChecked == true;
        bool symbols = _genSymbolsCheck.IsChecked == true;

        string pw = GeneratePassword(len, upper, lower, numbers, symbols);
        _generatedPasswordTxt.Text = pw;
    }

    private string GeneratePassword(int length, bool useUpper, bool useLower, bool useNumbers, bool useSymbols)
    {
        var charSet = new System.Text.StringBuilder();
        if (useLower) charSet.Append("abcdefghijklmnopqrstuvwxyz");
        if (useUpper) charSet.Append("ABCDEFGHIJKLMNOPQRSTUVWXYZ");
        if (useNumbers) charSet.Append("0123456789");
        if (useSymbols) charSet.Append("!@#$%^&*()_+-=[]{}|;:,.<>?");

        if (charSet.Length == 0)
        {
            return string.Empty;
        }

        var rand = new Random();
        var password = new System.Text.StringBuilder();
        for (int i = 0; i < length; i++)
        {
            int idx = rand.Next(charSet.Length);
            password.Append(charSet[idx]);
        }
        return password.ToString();
    }

    private void OnCopyPasswordClicked(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_generatedPasswordTxt.Text))
        {
            try
            {
                Clipboard.SetText(_generatedPasswordTxt.Text);
                string okMsg = TryFindResource("PdfMsgCopied") as string ?? "Password copied to clipboard!";
                MessageBox.Show(okMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void OnEncryptExecuteClicked(object sender, RoutedEventArgs e)
    {
        if (_encryptFiles.Count == 0)
        {
            string failFiles = TryFindResource("PdfMsgNoFilesEncrypt") as string ?? "Please add PDF files to encrypt.";
            MessageBox.Show(failFiles, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string userPw = _userPasswordBox.Password;
        string ownerPw = _ownerPasswordBox.Password;

        if (string.IsNullOrEmpty(userPw) && string.IsNullOrEmpty(ownerPw))
        {
            string failPw = TryFindResource("PdfMsgSelectPassword") as string ?? "Please enter at least one password (User Password or Owner Password) to encrypt.";
            MessageBox.Show(failPw, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string destDir = _encryptDestDirTxt.Text;
        if (string.IsNullOrWhiteSpace(destDir) || !Directory.Exists(destDir))
        {
            string failDest = TryFindResource("PdfMsgSelectDest") as string ?? "Please select a destination path.";
            MessageBox.Show(failDest, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            foreach (var file in _encryptFiles)
            {
                string filename = Path.GetFileNameWithoutExtension(file);
                string destFile = Path.Combine(destDir, $"{filename}_encrypted.pdf");
                PdfEngine.EncryptFile(file, destFile, userPw, ownerPw);
            }

            string successMsg = string.Format(
                TryFindResource("PdfMsgEncryptSuccessMulti") as string ?? "Successfully encrypted {0} PDF files!",
                _encryptFiles.Count
            );
            MessageBox.Show(successMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgEncryptFailed") as string ?? "Failed to encrypt PDF file: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Tab 5: Images to PDF

    private ListBox _imagesListBox = null!;
    private readonly List<string> _imagesToPdfFiles = new();
    private TextBox _imagesDestTextBox = null!;
    private TextBlock _imagesDragDropWatermark = null!;

    private UIElement CreateImagesToPdfTabContent()
    {
        var mainGrid = new Grid { Margin = new Thickness(10) };
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Workspace
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Destination Path
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Convert Button

        // Workspace: List (Left) & Controls (Right)
        var workspaceGrid = new Grid();
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120, GridUnitType.Pixel) });

        _imagesListBox = new ListBox
        {
            AllowDrop = true
        };
        StyleListBox(_imagesListBox);
        _imagesListBox.DragOver += OnImagesDragOver;
        _imagesListBox.Drop += OnImagesDrop;

        var imagesListGrid = new Grid { Margin = new Thickness(0, 0, 10, 10) };
        imagesListGrid.Children.Add(_imagesListBox);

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
        imagesListGrid.Children.Add(_imagesDragDropWatermark);

        Grid.SetColumn(imagesListGrid, 0);
        workspaceGrid.Children.Add(imagesListGrid);

        var buttonsPanel = new StackPanel();
        var addBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(addBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        addBtn.SetResourceReference(Button.ContentProperty, "PdfImagesToAdd");
        addBtn.Click += OnImagesAddClicked;

        var removeBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(removeBtn, "ButtonRedBgBrush", "ButtonRedTextBrush", "ButtonRedHoverBgBrush");
        removeBtn.SetResourceReference(Button.ContentProperty, "PdfImagesToRemove");
        removeBtn.Click += OnImagesRemoveClicked;

        var moveUpBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(moveUpBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        moveUpBtn.SetResourceReference(Button.ContentProperty, "PdfImagesToUp");
        moveUpBtn.Click += OnImagesMoveUpClicked;

        var moveDownBtn = new Button { Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(moveDownBtn, "ButtonBgBrush", "ButtonTextBrush", "ButtonHoverBgBrush");
        moveDownBtn.SetResourceReference(Button.ContentProperty, "PdfImagesToDown");
        moveDownBtn.Click += OnImagesMoveDownClicked;

        var clearBtn = new Button();
        StyleButton(clearBtn, "ButtonGreyBgBrush", "ButtonGreyTextBrush", "ButtonGreyHoverBgBrush");
        clearBtn.SetResourceReference(Button.ContentProperty, "PdfImagesToClear");
        clearBtn.Click += (s, e) => { _imagesToPdfFiles.Clear(); UpdateImagesList(); };

        buttonsPanel.Children.Add(addBtn);
        buttonsPanel.Children.Add(removeBtn);
        buttonsPanel.Children.Add(moveUpBtn);
        buttonsPanel.Children.Add(moveDownBtn);
        buttonsPanel.Children.Add(clearBtn);
        Grid.SetColumn(buttonsPanel, 1);
        workspaceGrid.Children.Add(buttonsPanel);

        Grid.SetRow(workspaceGrid, 0);
        mainGrid.Children.Add(workspaceGrid);

        // Destination Path Selection
        _imagesDestTextBox = new TextBox { Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, "images_converted.pdf") };
        var destBrowseBtn = new Button();
        destBrowseBtn.SetResourceReference(Button.ContentProperty, "PdfMergeSaveAs");
        destBrowseBtn.Click += OnImagesSaveAsClicked;
        var destRow = CreateFileRow("PdfImagesToPdfDest", _imagesDestTextBox, destBrowseBtn);
        Grid.SetRow(destRow, 1);
        mainGrid.Children.Add(destRow);

        // Large Action Button
        var convertBtn = new Button { Height = 40, Margin = new Thickness(0, 5, 0, 0) };
        StyleButton(convertBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        convertBtn.SetResourceReference(Button.ContentProperty, "PdfImagesToPdfBtn");
        convertBtn.Click += OnImagesExecuteClicked;
        Grid.SetRow(convertBtn, 2);
        mainGrid.Children.Add(convertBtn);

        var container = CreateControlContainer(mainGrid);
        return container;
    }

    private static readonly HashSet<string> SupportedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".heic", ".bmp", ".tiff", ".tif", ".gif", ".ico", ".tga"
    };

    private void OnImagesDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void OnImagesDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files != null)
            {
                foreach (var path in files)
                {
                    if (Directory.Exists(path))
                    {
                        try
                        {
                            var imgFiles = Directory.EnumerateFiles(path)
                                .Where(f => SupportedImageExtensions.Contains(Path.GetExtension(f)));
                            foreach (var file in imgFiles)
                            {
                                if (!_imagesToPdfFiles.Contains(file))
                                {
                                    _imagesToPdfFiles.Add(file);
                                }
                            }
                        }
                        catch { }
                    }
                    else if (File.Exists(path) && SupportedImageExtensions.Contains(Path.GetExtension(path)))
                    {
                        if (!_imagesToPdfFiles.Contains(path))
                        {
                            _imagesToPdfFiles.Add(path);
                        }
                    }
                }
                UpdateImagesList();
            }
            e.Handled = true;
        }
    }

    private void OnImagesAddClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "Image Files|*.jpg;*.jpeg;*.png;*.webp;*.heic;*.bmp;*.tiff;*.tif;*.gif;*.ico;*.tga"
        };
        if (dlg.ShowDialog() == true)
        {
            foreach (var file in dlg.FileNames)
            {
                if (!_imagesToPdfFiles.Contains(file))
                {
                    _imagesToPdfFiles.Add(file);
                }
            }
            UpdateImagesList();
        }
    }

    private void OnImagesRemoveClicked(object sender, RoutedEventArgs e)
    {
        var selectedIdx = _imagesListBox.SelectedIndex;
        if (selectedIdx >= 0 && selectedIdx < _imagesToPdfFiles.Count)
        {
            _imagesToPdfFiles.RemoveAt(selectedIdx);
            UpdateImagesList();
            if (_imagesToPdfFiles.Count > 0)
            {
                _imagesListBox.SelectedIndex = Math.Min(selectedIdx, _imagesToPdfFiles.Count - 1);
            }
        }
    }

    private void OnImagesMoveUpClicked(object sender, RoutedEventArgs e)
    {
        var idx = _imagesListBox.SelectedIndex;
        if (idx > 0 && idx < _imagesToPdfFiles.Count)
        {
            var temp = _imagesToPdfFiles[idx];
            _imagesToPdfFiles[idx] = _imagesToPdfFiles[idx - 1];
            _imagesToPdfFiles[idx - 1] = temp;
            UpdateImagesList();
            _imagesListBox.SelectedIndex = idx - 1;
        }
    }

    private void OnImagesMoveDownClicked(object sender, RoutedEventArgs e)
    {
        var idx = _imagesListBox.SelectedIndex;
        if (idx >= 0 && idx < _imagesToPdfFiles.Count - 1)
        {
            var temp = _imagesToPdfFiles[idx];
            _imagesToPdfFiles[idx] = _imagesToPdfFiles[idx + 1];
            _imagesToPdfFiles[idx + 1] = temp;
            UpdateImagesList();
            _imagesListBox.SelectedIndex = idx + 1;
        }
    }

    private void UpdateImagesList()
    {
        _imagesListBox.Items.Clear();
        foreach (var file in _imagesToPdfFiles)
        {
            var rowGrid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Filename
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100, GridUnitType.Pixel) }); // Size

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

            string sizeStr = "Unknown";
            try
            {
                var fi = new FileInfo(file);
                double len = fi.Length;
                sizeStr = len > 1024 * 1024 ? $"{(len / (1024 * 1024)):F1} MB" : $"{(len / 1024):F0} KB";
            }
            catch { }

            var sizeText = new TextBlock
            {
                Text = sizeStr,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = System.Windows.TextAlignment.Right,
                Margin = new Thickness(5, 0, 10, 0),
                Opacity = 0.6
            };
            Grid.SetColumn(sizeText, 1);
            rowGrid.Children.Add(sizeText);

            _imagesListBox.Items.Add(rowGrid);
        }
        _imagesDragDropWatermark.Visibility = _imagesToPdfFiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnImagesSaveAsClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "PDF Documents|*.pdf",
            DefaultExt = "pdf"
        };
        if (dlg.ShowDialog() == true)
        {
            _imagesDestTextBox.Text = dlg.FileName;
        }
    }

    private void OnImagesExecuteClicked(object sender, RoutedEventArgs e)
    {
        if (_imagesToPdfFiles.Count < 1)
        {
            string warnMsg = TryFindResource("PdfMsgAddImages") as string ?? "Please add at least 1 image to convert.";
            MessageBox.Show(warnMsg, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string dest = _imagesDestTextBox.Text;
        if (string.IsNullOrWhiteSpace(dest))
        {
            string saveMsg = TryFindResource("PdfMsgSelectSave") as string ?? "Please select where to save the merged PDF document.";
            MessageBox.Show(saveMsg, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            PdfEngine.ConvertImagesToPdf(_imagesToPdfFiles, dest);
            string successMsg = TryFindResource("PdfMsgImagesSuccess") as string ?? "Converted to PDF successfully!";
            MessageBox.Show(successMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgImagesFailed") as string ?? "Failed to convert images to PDF: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Tab 6: Rotate PDF Pages

    private TextBox _rotateSourceTxt = null!;
    private ComboBox _rotateAngleCombo = null!;
    private TextBox _rotateRangeTxt = null!;
    private TextBox _rotateDestTxt = null!;

    private UIElement CreateRotatePdfTabContent()
    {
        var mainPanel = new StackPanel { Margin = new Thickness(10) };

        // Source PDF
        _rotateSourceTxt = new TextBox();
        var srcBrowseBtn = new Button();
        srcBrowseBtn.SetResourceReference(Button.ContentProperty, "BrowseFolder");
        srcBrowseBtn.Click += (s, e) =>
        {
            var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
            if (dlg.ShowDialog() == true)
            {
                _rotateSourceTxt.Text = dlg.FileName;
                _rotateDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_rotated.pdf");
            }
        };
        mainPanel.Children.Add(CreateFileRow("PdfRotateSource", _rotateSourceTxt, srcBrowseBtn));

        // Angle Selector & Page Range Row
        var optionsGrid = new Grid();
        optionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        optionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10, GridUnitType.Pixel) }); // Spacing
        optionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _rotateAngleCombo = new ComboBox { Margin = new Thickness(0, 2, 0, 2) };
        var item90 = new ComboBoxItem { Tag = 90 };
        item90.SetResourceReference(ContentProperty, "PdfAngle90");
        var item180 = new ComboBoxItem { Tag = 180 };
        item180.SetResourceReference(ContentProperty, "PdfAngle180");
        var item270 = new ComboBoxItem { Tag = 270 };
        item270.SetResourceReference(ContentProperty, "PdfAngle270");
        _rotateAngleCombo.Items.Add(item90);
        _rotateAngleCombo.Items.Add(item180);
        _rotateAngleCombo.Items.Add(item270);
        _rotateAngleCombo.SelectedIndex = 0;

        var angleRow = CreateInputRow("PdfRotateAngle", _rotateAngleCombo);
        Grid.SetColumn(angleRow, 0);
        optionsGrid.Children.Add(angleRow);

        _rotateRangeTxt = new TextBox { Margin = new Thickness(0, 2, 0, 2) };
        var rangeRow = CreateInputRow("PdfRotateRange", _rotateRangeTxt);
        Grid.SetColumn(rangeRow, 2);
        optionsGrid.Children.Add(rangeRow);

        mainPanel.Children.Add(optionsGrid);

        // Destination PDF
        _rotateDestTxt = new TextBox { Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, "rotated.pdf") };
        var destBrowseBtn = new Button();
        destBrowseBtn.SetResourceReference(Button.ContentProperty, "PdfMergeSaveAs");
        destBrowseBtn.Click += (s, e) =>
        {
            var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
            if (dlg.ShowDialog() == true)
            {
                _rotateDestTxt.Text = dlg.FileName;
            }
        };
        mainPanel.Children.Add(CreateFileRow("PdfRotateDest", _rotateDestTxt, destBrowseBtn));

        // Action Button
        var actionBtn = new Button { Height = 40, Margin = new Thickness(0, 10, 0, 0) };
        StyleButton(actionBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        actionBtn.SetResourceReference(Button.ContentProperty, "PdfRotateBtn");
        actionBtn.Click += OnRotateExecuteClicked;
        mainPanel.Children.Add(actionBtn);

        var container = CreateControlContainer(mainPanel);
        container.AllowDrop = true;
        container.DragOver += OnPdfDragOver;
        container.Drop += OnRotateDrop;
        return container;
    }

    private void OnRotateDrop(object sender, DragEventArgs e)
    {
        var pdf = GetFirstPdfFromDrop(e);
        if (pdf != null)
        {
            _rotateSourceTxt.Text = pdf;
            _rotateDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(pdf)}_rotated.pdf");
            e.Handled = true;
        }
    }

    private void OnRotateExecuteClicked(object sender, RoutedEventArgs e)
    {
        string src = _rotateSourceTxt.Text;
        string dest = _rotateDestTxt.Text;
        string range = _rotateRangeTxt.Text;

        if (string.IsNullOrWhiteSpace(src) || !File.Exists(src))
        {
            string failSrc = TryFindResource("PdfMsgSelectSource") as string ?? "Please select a valid source PDF file.";
            MessageBox.Show(failSrc, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(dest))
        {
            string failDest = TryFindResource("PdfMsgSelectDest") as string ?? "Please select a destination path.";
            MessageBox.Show(failDest, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        int angle = 90;
        if (_rotateAngleCombo.SelectedItem is ComboBoxItem selectedItem && selectedItem.Tag is int tagVal)
        {
            angle = tagVal;
        }

        try
        {
            PdfEngine.RotatePages(src, dest, angle, range);
            string okMsg = TryFindResource("PdfMsgRotateSuccess") as string ?? "PDF pages rotated successfully!";
            MessageBox.Show(okMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgRotateFailed") as string ?? "Failed to rotate PDF pages: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Drag & Drop Support

    private void OnPdfDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void OnMergeListDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files != null)
            {
                foreach (var path in files)
                {
                    if (Directory.Exists(path))
                    {
                        try
                        {
                            var pdfFiles = Directory.EnumerateFiles(path)
                                .Where(f => System.IO.Path.GetExtension(f).Equals(".pdf", StringComparison.OrdinalIgnoreCase));
                            foreach (var file in pdfFiles)
                            {
                                if (!_mergeFiles.Contains(file))
                                {
                                    _mergeFiles.Add(file);
                                }
                            }
                        }
                        catch { }
                    }
                    else if (File.Exists(path) && System.IO.Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!_mergeFiles.Contains(path))
                        {
                            _mergeFiles.Add(path);
                        }
                    }
                }
                UpdateMergeList();
            }
            e.Handled = true;
        }
    }

    private string? GetFirstPdfFromDrop(DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files != null)
            {
                foreach (var path in files)
                {
                    if (Directory.Exists(path))
                    {
                        try
                        {
                            var firstPdf = Directory.EnumerateFiles(path)
                                .FirstOrDefault(f => System.IO.Path.GetExtension(f).Equals(".pdf", StringComparison.OrdinalIgnoreCase));
                            if (firstPdf != null)
                            {
                                return firstPdf;
                            }
                        }
                        catch { }
                    }
                    else if (File.Exists(path) && System.IO.Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                    {
                        return path;
                    }
                }
            }
        }
        return null;
    }

    private void OnExtractDrop(object sender, DragEventArgs e)
    {
        var pdf = GetFirstPdfFromDrop(e);
        if (pdf != null)
        {
            _extractSourceTxt.Text = pdf;
            _extractDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(pdf)}_extracted.pdf");
            e.Handled = true;
        }
    }

    private void OnInsertDrop(object sender, DragEventArgs e)
    {
        var pdf = GetFirstPdfFromDrop(e);
        if (pdf != null)
        {
            _insertSourceTxt.Text = pdf;
            _insertDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(pdf)}_modified.pdf");
            e.Handled = true;
        }
    }

    private void OnEncryptContainerDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files != null)
            {
                foreach (var path in files)
                {
                    if (Directory.Exists(path))
                    {
                        try
                        {
                            var pdfFiles = Directory.EnumerateFiles(path)
                                .Where(f => System.IO.Path.GetExtension(f).Equals(".pdf", StringComparison.OrdinalIgnoreCase));
                            foreach (var file in pdfFiles)
                            {
                                if (!_encryptFiles.Contains(file))
                                {
                                    _encryptFiles.Add(file);
                                }
                            }
                        }
                        catch { }
                    }
                    else if (File.Exists(path) && System.IO.Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!_encryptFiles.Contains(path))
                        {
                            _encryptFiles.Add(path);
                        }
                    }
                }
                UpdateEncryptList();
            }
            e.Handled = true;
        }
    }

    #endregion
}

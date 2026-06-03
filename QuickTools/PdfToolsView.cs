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
    // Color Palette matching the main app
    private static readonly Color DarkBg = Color.FromRgb(18, 18, 18);
    private static readonly Color CardBg = Color.FromRgb(29, 29, 29);
    private static readonly Color AccentColor = Color.FromRgb(0, 173, 181); // Teal
    private static readonly Color AccentHover = Color.FromRgb(0, 210, 220);
    private static readonly Color TextWhite = Color.FromRgb(245, 245, 245);
    private static readonly Color TextGrey = Color.FromRgb(150, 150, 150);
    private static readonly Color BorderColor = Color.FromRgb(45, 45, 48);

    public PdfToolsView()
    {
        InitializeView();
    }

    private void InitializeView()
    {
        Background = new SolidColorBrush(DarkBg);
        Foreground = new SolidColorBrush(TextWhite);

        // Root layout
        var rootGrid = new Grid { Margin = new Thickness(10) };
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // View Title
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Tabs Workspace

        // Header Label
        var headerPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 15) };
        var titleText = new TextBlock
        {
            Text = "PDF UTILITIES",
            FontSize = 24,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(AccentColor)
        };
        var subtitleText = new TextBlock
        {
            Text = "Merge documents, extract specific page ranges, insert blank pages, or secure PDFs with password encryption.",
            FontSize = 11,
            Foreground = new SolidColorBrush(TextGrey),
            Margin = new Thickness(2, 2, 0, 0)
        };
        headerPanel.Children.Add(titleText);
        headerPanel.Children.Add(subtitleText);
        Grid.SetRow(headerPanel, 0);
        rootGrid.Children.Add(headerPanel);

        // TabControl Workspace
        var tabControl = new TabControl
        {
            Background = new SolidColorBrush(CardBg),
            BorderBrush = new SolidColorBrush(BorderColor),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 5, 0, 0)
        };

        // Style the TabControl items
        var tabItemStyle = new Style(typeof(TabItem));
        
        var template = new ControlTemplate(typeof(TabItem));
        
        var borderFactory = new FrameworkElementFactory(typeof(Border));
        borderFactory.Name = "TabBorder";
        borderFactory.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(24, 24, 24)));
        borderFactory.SetValue(Border.BorderBrushProperty, new SolidColorBrush(BorderColor));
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
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(36, 36, 38)), "TabBorder"));
        hoverTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(BorderColor), "TabBorder"));
        hoverTrigger.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(TextWhite)));
        template.Triggers.Add(hoverTrigger);

        // 2. Selected Trigger
        var selectedTrigger = new Trigger { Property = TabItem.IsSelectedProperty, Value = true };
        selectedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(CardBg), "TabBorder"));
        selectedTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(AccentColor), "TabBorder"));
        selectedTrigger.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1, 3, 1, 0), "TabBorder"));
        selectedTrigger.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(AccentColor)));
        selectedTrigger.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
        template.Triggers.Add(selectedTrigger);

        // Default inactive setters
        tabItemStyle.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(TextGrey)));
        tabItemStyle.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(24, 24, 24))));
        tabItemStyle.Setters.Add(new Setter(Control.TemplateProperty, template));

        tabControl.Resources.Add(typeof(TabItem), tabItemStyle);

        // Tab Items
        tabControl.Items.Add(CreateTabItem("Merge PDFs", CreateMergeTabContent()));
        tabControl.Items.Add(CreateTabItem("Extract Pages", CreateExtractTabContent()));
        tabControl.Items.Add(CreateTabItem("Insert Page", CreateInsertTabContent()));
        tabControl.Items.Add(CreateTabItem("Encrypt PDF", CreateEncryptTabContent()));

        Grid.SetRow(tabControl, 1);
        rootGrid.Children.Add(tabControl);

        Content = rootGrid;
    }

    private static TabItem CreateTabItem(string header, UIElement content)
    {
        return new TabItem
        {
            Header = header,
            Content = content
        };
    }

    private static void StyleButton(Button btn, Color bg, Color fg, Color hoverBg)
    {
        btn.Background = new SolidColorBrush(bg);
        btn.Foreground = new SolidColorBrush(fg);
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
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(hoverBg), "ButtonBorder"));
        template.Triggers.Add(hoverTrigger);

        btn.Template = template;
    }

    private static Border CreateControlContainer(UIElement content)
    {
        return new Border
        {
            Background = new SolidColorBrush(CardBg),
            Padding = new Thickness(15),
            Child = content
        };
    }

    private static Grid CreateFileRow(string label, TextBox textBox, Button browseBtn)
    {
        var grid = new Grid { Margin = new Thickness(0, 5, 0, 15) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var textLabel = new TextBlock
        {
            Text = label,
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(AccentColor),
            Margin = new Thickness(0, 0, 0, 4)
        };
        Grid.SetRow(textLabel, 0);
        grid.Children.Add(textLabel);

        var innerGrid = new Grid();
        innerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        innerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        textBox.Background = new SolidColorBrush(DarkBg);
        textBox.Foreground = new SolidColorBrush(TextWhite);
        textBox.BorderBrush = new SolidColorBrush(BorderColor);
        textBox.Padding = new Thickness(5);
        textBox.IsReadOnly = true;
        Grid.SetColumn(textBox, 0);
        innerGrid.Children.Add(textBox);

        StyleButton(browseBtn, Color.FromRgb(50, 50, 50), TextWhite, Color.FromRgb(70, 70, 70));
        browseBtn.Width = 80;
        browseBtn.Margin = new Thickness(5, 0, 0, 0);
        Grid.SetColumn(browseBtn, 1);
        innerGrid.Children.Add(browseBtn);

        Grid.SetRow(innerGrid, 1);
        grid.Children.Add(innerGrid);

        return grid;
    }

    private static Grid CreateInputRow(string label, Control inputElement)
    {
        var grid = new Grid { Margin = new Thickness(0, 5, 0, 15) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var textLabel = new TextBlock
        {
            Text = label,
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(AccentColor),
            Margin = new Thickness(0, 0, 0, 4)
        };
        Grid.SetRow(textLabel, 0);
        grid.Children.Add(textLabel);

        inputElement.Background = new SolidColorBrush(DarkBg);
        inputElement.Foreground = new SolidColorBrush(TextWhite);
        inputElement.BorderBrush = new SolidColorBrush(BorderColor);
        inputElement.Padding = new Thickness(5);
        Grid.SetRow(inputElement, 1);
        grid.Children.Add(inputElement);

        return grid;
    }

    #region Tab 1: Merge PDFs

    private ListBox _mergeListBox = null!;
    private readonly List<string> _mergeFiles = new();
    private TextBox _mergeDestTextBox = null!;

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
            Background = new SolidColorBrush(DarkBg),
            Foreground = new SolidColorBrush(TextWhite),
            BorderBrush = new SolidColorBrush(BorderColor),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 10, 10)
        };
        Grid.SetColumn(_mergeListBox, 0);
        workspaceGrid.Children.Add(_mergeListBox);

        var buttonsPanel = new StackPanel();
        var addBtn = new Button { Content = "Add PDFs...", Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(addBtn, AccentColor, TextWhite, AccentHover);
        addBtn.Click += OnMergeAddClicked;

        var removeBtn = new Button { Content = "Remove", Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(removeBtn, Color.FromRgb(80, 40, 40), TextWhite, Color.FromRgb(100, 50, 50));
        removeBtn.Click += OnMergeRemoveClicked;

        var moveUpBtn = new Button { Content = "Move Up", Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(moveUpBtn, Color.FromRgb(50, 50, 50), TextWhite, Color.FromRgb(70, 70, 70));
        moveUpBtn.Click += OnMergeMoveUpClicked;

        var moveDownBtn = new Button { Content = "Move Down", Margin = new Thickness(0, 0, 0, 5) };
        StyleButton(moveDownBtn, Color.FromRgb(50, 50, 50), TextWhite, Color.FromRgb(70, 70, 70));
        moveDownBtn.Click += OnMergeMoveDownClicked;

        var clearBtn = new Button { Content = "Clear All" };
        StyleButton(clearBtn, Color.FromRgb(80, 80, 80), TextWhite, Color.FromRgb(100, 100, 100));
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
        _mergeDestTextBox = new TextBox();
        var destBrowseBtn = new Button { Content = "Save As..." };
        destBrowseBtn.Click += OnMergeSaveAsClicked;
        var destRow = CreateFileRow("SAVE MERGED PDF TO", _mergeDestTextBox, destBrowseBtn);
        Grid.SetRow(destRow, 1);
        mainGrid.Children.Add(destRow);

        // Large Action Button
        var mergeBtn = new Button { Content = "MERGE PDF DOCUMENTS", Height = 40, Margin = new Thickness(0, 5, 0, 0) };
        StyleButton(mergeBtn, AccentColor, TextWhite, AccentHover);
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
            _mergeListBox.Items.Add(Path.GetFileName(file));
        }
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
            MessageBox.Show("Please add at least 2 PDF files to merge.", "Merged PDFs", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string dest = _mergeDestTextBox.Text;
        if (string.IsNullOrWhiteSpace(dest))
        {
            MessageBox.Show("Please select where to save the merged PDF document.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            PdfEngine.MergeFiles(_mergeFiles, dest);
            MessageBox.Show("PDF files merged successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to merge PDF files: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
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
        var srcBrowseBtn = new Button { Content = "Browse..." };
        srcBrowseBtn.Click += (s, e) =>
        {
            var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
            if (dlg.ShowDialog() == true)
            {
                _extractSourceTxt.Text = dlg.FileName;
                // Auto-suggest destination path
                _extractDestTxt.Text = Path.Combine(Path.GetDirectoryName(dlg.FileName)!, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_extracted.pdf");
            }
        };
        mainPanel.Children.Add(CreateFileRow("SOURCE PDF DOCUMENT", _extractSourceTxt, srcBrowseBtn));

        // Page Range Input
        _extractRangeTxt = new TextBox { Margin = new Thickness(0, 2, 0, 2) };
        var rangeRow = CreateInputRow("PAGES TO KEEP (e.g., 1-4, 6, 8-10)", _extractRangeTxt);
        mainPanel.Children.Add(rangeRow);

        // Destination PDF
        _extractDestTxt = new TextBox();
        var destBrowseBtn = new Button { Content = "Save As..." };
        destBrowseBtn.Click += (s, e) =>
        {
            var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
            if (dlg.ShowDialog() == true)
            {
                _extractDestTxt.Text = dlg.FileName;
            }
        };
        mainPanel.Children.Add(CreateFileRow("SAVE EXTRACTED PDF TO", _extractDestTxt, destBrowseBtn));

        // Action Button
        var actionBtn = new Button { Content = "EXTRACT PAGES", Height = 40, Margin = new Thickness(0, 10, 0, 0) };
        StyleButton(actionBtn, AccentColor, TextWhite, AccentHover);
        actionBtn.Click += OnExtractExecuteClicked;
        mainPanel.Children.Add(actionBtn);

        return CreateControlContainer(mainPanel);
    }

    private void OnExtractExecuteClicked(object sender, RoutedEventArgs e)
    {
        string src = _extractSourceTxt.Text;
        string dest = _extractDestTxt.Text;
        string range = _extractRangeTxt.Text;

        if (string.IsNullOrWhiteSpace(src) || !File.Exists(src))
        {
            MessageBox.Show("Please select a valid source PDF file.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(range))
        {
            MessageBox.Show("Please specify the page range to extract (e.g. 1-3, 5).", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(dest))
        {
            MessageBox.Show("Please select a destination path.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            PdfEngine.ExtractPages(src, dest, range);
            MessageBox.Show("Pages extracted successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to extract pages: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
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
        var srcBrowseBtn = new Button { Content = "Browse..." };
        srcBrowseBtn.Click += (s, e) =>
        {
            var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
            if (dlg.ShowDialog() == true)
            {
                _insertSourceTxt.Text = dlg.FileName;
                _insertDestTxt.Text = Path.Combine(Path.GetDirectoryName(dlg.FileName)!, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_modified.pdf");
            }
        };
        mainPanel.Children.Add(CreateFileRow("SOURCE PDF DOCUMENT", _insertSourceTxt, srcBrowseBtn));

        // After Page Number Input
        _insertAfterTxt = new TextBox { Margin = new Thickness(0, 2, 0, 2) };
        var afterRow = CreateInputRow("INSERT BLANK PAGE AFTER PAGE NUMBER (Enter 0 for very beginning)", _insertAfterTxt);
        mainPanel.Children.Add(afterRow);

        // Destination PDF
        _insertDestTxt = new TextBox();
        var destBrowseBtn = new Button { Content = "Save As..." };
        destBrowseBtn.Click += (s, e) =>
        {
            var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
            if (dlg.ShowDialog() == true)
            {
                _insertDestTxt.Text = dlg.FileName;
            }
        };
        mainPanel.Children.Add(CreateFileRow("SAVE OUTPUT PDF TO", _insertDestTxt, destBrowseBtn));

        // Action Button
        var actionBtn = new Button { Content = "INSERT BLANK PAGE", Height = 40, Margin = new Thickness(0, 10, 0, 0) };
        StyleButton(actionBtn, AccentColor, TextWhite, AccentHover);
        actionBtn.Click += OnInsertExecuteClicked;
        mainPanel.Children.Add(actionBtn);

        return CreateControlContainer(mainPanel);
    }

    private void OnInsertExecuteClicked(object sender, RoutedEventArgs e)
    {
        string src = _insertSourceTxt.Text;
        string dest = _insertDestTxt.Text;
        string afterStr = _insertAfterTxt.Text;

        if (string.IsNullOrWhiteSpace(src) || !File.Exists(src))
        {
            MessageBox.Show("Please select a valid source PDF file.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(afterStr, out int afterPage) || afterPage < 0)
        {
            MessageBox.Show("Please enter a valid page number (0 or greater).", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(dest))
        {
            MessageBox.Show("Please select a destination path.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            PdfEngine.InsertBlankPage(src, dest, afterPage);
            MessageBox.Show("Blank page inserted successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to insert page: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Tab 4: Password & Encryption

    private TextBox _encryptSourceTxt = null!;
    private TextBox _encryptDestTxt = null!;
    private PasswordBox _userPasswordBox = null!;
    private PasswordBox _ownerPasswordBox = null!;

    private UIElement CreateEncryptTabContent()
    {
        var mainPanel = new StackPanel { Margin = new Thickness(10) };

        // Source PDF
        _encryptSourceTxt = new TextBox();
        var srcBrowseBtn = new Button { Content = "Browse..." };
        srcBrowseBtn.Click += (s, e) =>
        {
            var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
            if (dlg.ShowDialog() == true)
            {
                _encryptSourceTxt.Text = dlg.FileName;
                _encryptDestTxt.Text = Path.Combine(Path.GetDirectoryName(dlg.FileName)!, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_encrypted.pdf");
            }
        };
        mainPanel.Children.Add(CreateFileRow("SOURCE PDF DOCUMENT", _encryptSourceTxt, srcBrowseBtn));

        // Passwords Row (Grid with 2 columns)
        var pwGrid = new Grid();
        pwGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pwGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10, GridUnitType.Pixel) }); // Spacing
        pwGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _userPasswordBox = new PasswordBox();
        var userRow = CreateInputRow("USER PASSWORD (Required to OPEN PDF)", _userPasswordBox);
        Grid.SetColumn(userRow, 0);
        pwGrid.Children.Add(userRow);

        _ownerPasswordBox = new PasswordBox();
        var ownerRow = CreateInputRow("OWNER PASSWORD (Required to EDIT/PRINT/COPY)", _ownerPasswordBox);
        Grid.SetColumn(ownerRow, 2);
        pwGrid.Children.Add(ownerRow);

        mainPanel.Children.Add(pwGrid);

        // Destination PDF
        _encryptDestTxt = new TextBox();
        var destBrowseBtn = new Button { Content = "Save As..." };
        destBrowseBtn.Click += (s, e) =>
        {
            var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
            if (dlg.ShowDialog() == true)
            {
                _encryptDestTxt.Text = dlg.FileName;
            }
        };
        mainPanel.Children.Add(CreateFileRow("SAVE ENCRYPTED PDF TO", _encryptDestTxt, destBrowseBtn));

        // Action Button
        var actionBtn = new Button { Content = "ENCRYPT PDF", Height = 40, Margin = new Thickness(0, 10, 0, 0) };
        StyleButton(actionBtn, AccentColor, TextWhite, AccentHover);
        actionBtn.Click += OnEncryptExecuteClicked;
        mainPanel.Children.Add(actionBtn);

        return CreateControlContainer(mainPanel);
    }

    private void OnEncryptExecuteClicked(object sender, RoutedEventArgs e)
    {
        string src = _encryptSourceTxt.Text;
        string dest = _encryptDestTxt.Text;
        string userPw = _userPasswordBox.Password;
        string ownerPw = _ownerPasswordBox.Password;

        if (string.IsNullOrWhiteSpace(src) || !File.Exists(src))
        {
            MessageBox.Show("Please select a valid source PDF file.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrEmpty(userPw) && string.IsNullOrEmpty(ownerPw))
        {
            MessageBox.Show("Please enter at least one password (User Password or Owner Password) to encrypt.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(dest))
        {
            MessageBox.Show("Please select a destination path.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            PdfEngine.EncryptFile(src, dest, userPw, ownerPw);
            MessageBox.Show("PDF file encrypted successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to encrypt PDF file: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion
}

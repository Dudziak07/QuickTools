using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace QuickTools.Desktop;

/// <summary>
/// The main window hosting the application sidebar and navigation container.
/// </summary>
public class MainWindow : Window
{
    private readonly ContentControl _contentArea;
    private readonly ImageConverterView _imageConverterView;
    private readonly PdfToolsView _pdfToolsView;
    private readonly CompressorView _compressorView;
    private readonly SettingsView _settingsView;

    private Button _btnImages = null!;
    private Button _btnPdf = null!;
    private Button _btnCompress = null!;
    private Button _btnSettings = null!;

    private string _currentView = "Images";

    public MainWindow()
    {
        InitializeWindowSettings();

        // Instantiate views
        _imageConverterView = new ImageConverterView();
        _pdfToolsView = new PdfToolsView();
        _compressorView = new CompressorView();
        _settingsView = new SettingsView();

        // Content area
        _contentArea = new ContentControl();

        CreateMainLayout();

        // Subscribe to resource change events to keep styling consistent
        ThemeAndLocaleManager.ResourceChanged += OnResourcesChanged;

        // Navigate to default view
        SwitchToView("Images");
    }

    private void InitializeWindowSettings()
    {
        Title = "QuickTools - Multi-Tool Desktop Utility (.NET 10.0)";
        Width = 1100;
        Height = 700;
        MinWidth = 1000;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SetResourceReference(BackgroundProperty, "WindowBgBrush");
        SetResourceReference(ForegroundProperty, "TextWhiteBrush");

        try
        {
            var logoUri = new Uri("pack://application:,,,/logo.png", UriKind.Absolute);
            Icon = new System.Windows.Media.Imaging.BitmapImage(logoUri);
        }
        catch { }
    }

    private void CreateMainLayout()
    {
        var mainGrid = new Grid();
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220, GridUnitType.Pixel) }); // Column 0: Sidebar
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });   // Column 1: Workspace

        // --- SIDEBAR PANEL ---
        var sidebarGrid = new Grid();
        sidebarGrid.SetResourceReference(Panel.BackgroundProperty, "SidebarBgBrush");
        
        sidebarGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Brand Header
        sidebarGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Nav Buttons
        sidebarGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer info

        // Sidebar right border divider
        var sidebarBorder = new Border
        {
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = sidebarGrid
        };
        sidebarBorder.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        Grid.SetColumn(sidebarBorder, 0);
        mainGrid.Children.Add(sidebarBorder);

        // Sidebar Brand Header
        var brandPanel = new StackPanel { Margin = new Thickness(20, 25, 20, 25) };
        var brandTitle = new TextBlock
        {
            FontSize = 22,
            FontWeight = FontWeights.Bold
        };
        brandTitle.SetResourceReference(TextBlock.TextProperty, "SidebarTitle");
        brandTitle.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");

        var brandSubtitle = new TextBlock
        {
            FontSize = 11,
            Margin = new Thickness(2, 2, 0, 0)
        };
        brandSubtitle.SetResourceReference(TextBlock.TextProperty, "SidebarSubtitle");
        brandSubtitle.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");

        brandPanel.Children.Add(brandTitle);
        brandPanel.Children.Add(brandSubtitle);
        Grid.SetRow(brandPanel, 0);
        sidebarGrid.Children.Add(brandPanel);

        // Navigation Buttons Panel
        var navPanel = new StackPanel { Margin = new Thickness(10, 5, 10, 5) };
        
        _btnImages = new Button
        {
            Margin = new Thickness(0, 0, 0, 8)
        };
        _btnImages.SetResourceReference(ContentControl.ContentProperty, "NavImages");
        _btnImages.Click += (s, e) => SwitchToView("Images");

        _btnPdf = new Button
        {
            Margin = new Thickness(0, 0, 0, 8)
        };
        _btnPdf.SetResourceReference(ContentControl.ContentProperty, "NavPdf");
        _btnPdf.Click += (s, e) => SwitchToView("PDF");

        _btnCompress = new Button
        {
            Margin = new Thickness(0, 0, 0, 8)
        };
        _btnCompress.SetResourceReference(ContentControl.ContentProperty, "NavCompress");
        _btnCompress.Click += (s, e) => SwitchToView("Compress");

        _btnSettings = new Button
        {
            Margin = new Thickness(0, 0, 0, 8)
        };
        _btnSettings.SetResourceReference(ContentControl.ContentProperty, "NavSettings");
        _btnSettings.Click += (s, e) => SwitchToView("Settings");

        navPanel.Children.Add(_btnImages);
        navPanel.Children.Add(_btnPdf);
        navPanel.Children.Add(_btnCompress);
        navPanel.Children.Add(_btnSettings);
        Grid.SetRow(navPanel, 1);
        sidebarGrid.Children.Add(navPanel);

        // Footer info
        var footerPanel = new StackPanel { Margin = new Thickness(20, 15, 20, 20) };
        var footerText = new TextBlock
        {
            Text = "QuickTools v1.1.0",
            FontSize = 10,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        footerText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");

        var footerSubText = new TextBlock
        {
            Text = ".NET 10.0 WPF App",
            FontSize = 9,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 0)
        };
        footerSubText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");

        footerPanel.Children.Add(footerText);
        footerPanel.Children.Add(footerSubText);
        Grid.SetRow(footerPanel, 2);
        sidebarGrid.Children.Add(footerPanel);

        // --- WORKSPACE CONTENT AREA ---
        Grid.SetColumn(_contentArea, 1);
        mainGrid.Children.Add(_contentArea);

        Content = mainGrid;
    }

    private void SwitchToView(string viewName)
    {
        _currentView = viewName;
        if (viewName == "Images")
        {
            _contentArea.Content = _imageConverterView;
            StyleSidebarButton(_btnImages, true);
            StyleSidebarButton(_btnPdf, false);
            StyleSidebarButton(_btnCompress, false);
            StyleSidebarButton(_btnSettings, false);
        }
        else if (viewName == "PDF")
        {
            _contentArea.Content = _pdfToolsView;
            StyleSidebarButton(_btnImages, false);
            StyleSidebarButton(_btnPdf, true);
            StyleSidebarButton(_btnCompress, false);
            StyleSidebarButton(_btnSettings, false);
        }
        else if (viewName == "Compress")
        {
            _contentArea.Content = _compressorView;
            StyleSidebarButton(_btnImages, false);
            StyleSidebarButton(_btnPdf, false);
            StyleSidebarButton(_btnCompress, true);
            StyleSidebarButton(_btnSettings, false);
        }
        else if (viewName == "Settings")
        {
            _contentArea.Content = _settingsView;
            StyleSidebarButton(_btnImages, false);
            StyleSidebarButton(_btnPdf, false);
            StyleSidebarButton(_btnCompress, false);
            StyleSidebarButton(_btnSettings, true);
        }
    }

    private void OnResourcesChanged()
    {
        // Re-apply style for current active button state
        SwitchToView(_currentView);
    }

    private void StyleSidebarButton(Button btn, bool isActive)
    {
        btn.SetResourceReference(Button.ForegroundProperty, isActive ? "TextWhiteBrush" : "TextGreyBrush");
        btn.SetResourceReference(Button.BackgroundProperty, isActive ? "CardBgBrush" : "SidebarBgBrush");
        if (!isActive)
        {
            btn.Background = Brushes.Transparent;
        }
        btn.BorderThickness = new Thickness(isActive ? 3 : 0, 0, 0, 0);
        btn.SetResourceReference(Button.BorderBrushProperty, "AccentBrush");
        btn.Padding = new Thickness(15, 12, 15, 12);
        btn.FontWeight = isActive ? FontWeights.Bold : FontWeights.Normal;
        btn.Cursor = Cursors.Hand;
        btn.HorizontalContentAlignment = HorizontalAlignment.Left;

        // Custom template to handle rounded corners or clean state
        var template = new ControlTemplate(typeof(Button));
        var borderFactory = new FrameworkElementFactory(typeof(Border)) { Name = "ButtonBorder" };
        borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
        borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
        borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));

        var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        presenterFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        presenterFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenterFactory.SetValue(ContentPresenter.MarginProperty, new TemplateBindingExtension(Button.PaddingProperty));

        borderFactory.AppendChild(presenterFactory);
        template.VisualTree = borderFactory;

        // Hover triggers
        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("CardBgBrush"), "ButtonBorder"));
        if (!isActive)
        {
            hoverTrigger.Setters.Add(new Setter(Button.ForegroundProperty, new DynamicResourceExtension("TextWhiteBrush")));
        }
        template.Triggers.Add(hoverTrigger);

        btn.Template = template;
    }
}

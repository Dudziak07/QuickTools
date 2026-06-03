using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ImageConverter;

/// <summary>
/// The main window hosting the application sidebar and navigation container.
/// </summary>
public class MainWindow : Window
{
    // Color Palette
    private static readonly Color DarkBg = Color.FromRgb(18, 18, 18);
    private static readonly Color SidebarBg = Color.FromRgb(25, 25, 25);
    private static readonly Color AccentColor = Color.FromRgb(0, 173, 181); // Teal
    private static readonly Color AccentHover = Color.FromRgb(0, 210, 220);
    private static readonly Color TextWhite = Color.FromRgb(245, 245, 245);
    private static readonly Color TextGrey = Color.FromRgb(150, 150, 150);
    private static readonly Color BorderColor = Color.FromRgb(45, 45, 48);

    private readonly ContentControl _contentArea;
    private readonly ImageConverterView _imageConverterView;
    private readonly PdfToolsView _pdfToolsView;

    private Button _btnImages = null!;
    private Button _btnPdf = null!;

    public MainWindow()
    {
        InitializeWindowSettings();

        // Instantiate views
        _imageConverterView = new ImageConverterView();
        _pdfToolsView = new PdfToolsView();

        // Content area
        _contentArea = new ContentControl();

        CreateMainLayout();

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
        Background = new SolidColorBrush(DarkBg);
        Foreground = new SolidColorBrush(TextWhite);
    }

    private void CreateMainLayout()
    {
        var mainGrid = new Grid();
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220, GridUnitType.Pixel) }); // Column 0: Sidebar
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });   // Column 1: Workspace

        // --- SIDEBAR PANEL ---
        var sidebarGrid = new Grid
        {
            Background = new SolidColorBrush(SidebarBg)
        };
        sidebarGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Brand Header
        sidebarGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Nav Buttons
        sidebarGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer info

        // Sidebar right border divider
        var sidebarBorder = new Border
        {
            BorderBrush = new SolidColorBrush(BorderColor),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = sidebarGrid
        };
        Grid.SetColumn(sidebarBorder, 0);
        mainGrid.Children.Add(sidebarBorder);

        // Sidebar Brand Header
        var brandPanel = new StackPanel { Margin = new Thickness(20, 25, 20, 25) };
        var brandTitle = new TextBlock
        {
            Text = "QUICKTOOLS",
            FontSize = 22,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(AccentColor)
        };
        var brandSubtitle = new TextBlock
        {
            Text = "Desktop Utility Toolbox",
            FontSize = 11,
            Foreground = new SolidColorBrush(TextGrey),
            Margin = new Thickness(2, 2, 0, 0)
        };
        brandPanel.Children.Add(brandTitle);
        brandPanel.Children.Add(brandSubtitle);
        Grid.SetRow(brandPanel, 0);
        sidebarGrid.Children.Add(brandPanel);

        // Navigation Buttons Panel
        var navPanel = new StackPanel { Margin = new Thickness(10, 5, 10, 5) };
        
        _btnImages = new Button
        {
            Content = "Image Converter",
            Margin = new Thickness(0, 0, 0, 8)
        };
        _btnImages.Click += (s, e) => SwitchToView("Images");

        _btnPdf = new Button
        {
            Content = "PDF Utilities",
            Margin = new Thickness(0, 0, 0, 8)
        };
        _btnPdf.Click += (s, e) => SwitchToView("PDF");

        navPanel.Children.Add(_btnImages);
        navPanel.Children.Add(_btnPdf);
        Grid.SetRow(navPanel, 1);
        sidebarGrid.Children.Add(navPanel);

        // Footer info
        var footerPanel = new StackPanel { Margin = new Thickness(20, 15, 20, 20) };
        var footerText = new TextBlock
        {
            Text = "QuickTools v1.1.0",
            FontSize = 10,
            Foreground = new SolidColorBrush(Color.FromRgb(100, 100, 100)),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        var footerSubText = new TextBlock
        {
            Text = ".NET 10.0 WPF App",
            FontSize = 9,
            Foreground = new SolidColorBrush(Color.FromRgb(80, 80, 80)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 0)
        };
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
        if (viewName == "Images")
        {
            _contentArea.Content = _imageConverterView;
            StyleSidebarButton(_btnImages, true);
            StyleSidebarButton(_btnPdf, false);
        }
        else if (viewName == "PDF")
        {
            _contentArea.Content = _pdfToolsView;
            StyleSidebarButton(_btnImages, false);
            StyleSidebarButton(_btnPdf, true);
        }
    }

    private void StyleSidebarButton(Button btn, bool isActive)
    {
        btn.Foreground = new SolidColorBrush(isActive ? TextWhite : TextGrey);
        btn.Background = new SolidColorBrush(isActive ? Color.FromRgb(40, 40, 42) : Colors.Transparent);
        btn.BorderThickness = new Thickness(isActive ? 3 : 0, 0, 0, 0);
        btn.BorderBrush = new SolidColorBrush(AccentColor);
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
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(40, 40, 42)), "ButtonBorder"));
        if (!isActive)
        {
            hoverTrigger.Setters.Add(new Setter(Button.ForegroundProperty, new SolidColorBrush(TextWhite)));
        }
        template.Triggers.Add(hoverTrigger);

        btn.Template = template;
    }
}

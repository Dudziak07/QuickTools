using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QuickTools.Desktop.Views;

namespace QuickTools.Desktop;

/// <summary>
/// Code-behind for the declarative XAML MainWindow shell.
/// </summary>
public partial class MainWindow : Window
{
    private readonly ImageConverterView _imageConverterView;
    private readonly PdfToolsView _pdfToolsView;
    private readonly CompressorView _compressorView;
    private readonly SettingsView _settingsView;
    private string _currentView = "Compress";

    public MainWindow()
    {
        InitializeComponent();

        _imageConverterView = new ImageConverterView();
        _pdfToolsView = new PdfToolsView();
        _compressorView = new CompressorView();
        _settingsView = new SettingsView();

        ThemeAndLocaleManager.ResourceChanged += OnResourcesChanged;
        SwitchToView("Compress");
    }

    private void OnNavImagesClicked(object sender, RoutedEventArgs e) => SwitchToView("Images");
    private void OnNavPdfClicked(object sender, RoutedEventArgs e) => SwitchToView("PDF");
    private void OnNavCompressClicked(object sender, RoutedEventArgs e) => SwitchToView("Compress");
    private void OnNavSettingsClicked(object sender, RoutedEventArgs e) => SwitchToView("Settings");

    private void SwitchToView(string viewName)
    {
        _currentView = viewName;
        if (viewName == "Images")
        {
            MainContentArea.Content = _imageConverterView;
            StyleSidebarButton(BtnImages, true);
            StyleSidebarButton(BtnPdf, false);
            StyleSidebarButton(BtnCompress, false);
            StyleSidebarButton(BtnSettings, false);
        }
        else if (viewName == "PDF")
        {
            MainContentArea.Content = _pdfToolsView;
            StyleSidebarButton(BtnImages, false);
            StyleSidebarButton(BtnPdf, true);
            StyleSidebarButton(BtnCompress, false);
            StyleSidebarButton(BtnSettings, false);
        }
        else if (viewName == "Compress")
        {
            MainContentArea.Content = _compressorView;
            StyleSidebarButton(BtnImages, false);
            StyleSidebarButton(BtnPdf, false);
            StyleSidebarButton(BtnCompress, true);
            StyleSidebarButton(BtnSettings, false);
        }
        else if (viewName == "Settings")
        {
            MainContentArea.Content = _settingsView;
            StyleSidebarButton(BtnImages, false);
            StyleSidebarButton(BtnPdf, false);
            StyleSidebarButton(BtnCompress, false);
            StyleSidebarButton(BtnSettings, true);
        }
    }

    private void OnResourcesChanged()
    {
        SwitchToView(_currentView);
    }

    private static void StyleSidebarButton(Button btn, bool isActive)
    {
        btn.SetResourceReference(ForegroundProperty, isActive ? "AccentBrush" : "TextGreyBrush");
        btn.SetResourceReference(BackgroundProperty, isActive ? "CardBgBrush" : "SidebarBgBrush");
        if (!isActive)
        {
            btn.Background = Brushes.Transparent;
        }
        btn.BorderThickness = new Thickness(isActive ? 3 : 0, 0, 0, 0);
        btn.SetResourceReference(BorderBrushProperty, "AccentBrush");
        btn.FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal;
    }
}

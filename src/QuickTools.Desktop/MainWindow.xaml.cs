using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using QuickTools.Desktop.Views;

namespace QuickTools.Desktop;

/// <summary>
/// Code-behind for the declarative XAML MainWindow shell.
/// </summary>
public partial class MainWindow : Window
{
    private const int DwmwaUseImmersiveDarkMode = 20;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly ImageConverterView _imageConverterView;
    private readonly PdfToolsView _pdfToolsView;
    private readonly CompressorView _compressorView;
    private readonly SettingsView _settingsView;
    private string _currentView = "Compress";

    public MainWindow()
    {
        InitializeComponent();

        var version = typeof(MainWindow).Assembly.GetName().Version;
        AppVersionText.Text = version is not null ? $"v{version.ToString(3)}" : "v1.2.1";

        _imageConverterView = new ImageConverterView();
        _pdfToolsView = new PdfToolsView();
        _compressorView = new CompressorView();
        _settingsView = new SettingsView();

        SourceInitialized += (_, _) => ApplyTitleBarTheme();
        PreviewKeyDown += OnMainWindowPreviewKeyDown;
        ThemeAndLocaleManager.ResourceChanged += OnResourcesChanged;
        SwitchToView("Compress");
    }

    private void OnNavImagesClicked(object sender, RoutedEventArgs e) => SwitchToView("Images");
    private void OnNavPdfClicked(object sender, RoutedEventArgs e) => SwitchToView("PDF");
    private void OnNavCompressClicked(object sender, RoutedEventArgs e) => SwitchToView("Compress");
    private void OnNavSettingsClicked(object sender, RoutedEventArgs e) => SwitchToView("Settings");

    private void OnMainWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.D1:
            case Key.NumPad1:
                SwitchToView("Compress");
                e.Handled = true;
                break;
            case Key.D2:
            case Key.NumPad2:
                SwitchToView("Images");
                e.Handled = true;
                break;
            case Key.D3:
            case Key.NumPad3:
                SwitchToView("PDF");
                e.Handled = true;
                break;
            case Key.OemComma:
                SwitchToView("Settings");
                e.Handled = true;
                break;
        }
    }

    private void SwitchToView(string viewName)
    {
        if (viewName != _currentView && viewName != "Settings" && _currentView != "Settings")
        {
            if (_currentView == "Compress" && !_compressorView.ViewModel.IsProcessing)
            {
                _compressorView.ViewModel.ClearFiles();
            }
            else if (_currentView == "Images" && !_imageConverterView.ViewModel.IsProcessing)
            {
                _imageConverterView.ViewModel.ClearFiles();
            }
            else if (_currentView == "PDF")
            {
                _pdfToolsView.ViewModel.ClearAllFiles();
            }
        }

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
        ApplyTitleBarTheme();
        SwitchToView(_currentView);
    }

    private void ApplyTitleBarTheme()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            int useDarkMode = ThemeAndLocaleManager.IsLightTheme ? 0 : 1;
            _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref useDarkMode, sizeof(int));
        }
        catch
        {
            // Ignore on unsupported Windows versions or headless test environments
        }
    }

    private static void StyleSidebarButton(Button btn, bool isActive)
    {
        btn.SetResourceReference(ForegroundProperty, isActive ? "TextWhiteBrush" : "TextGreyBrush");
        if (isActive)
        {
            btn.SetResourceReference(BackgroundProperty, "ButtonBgBrush");
        }
        else
        {
            btn.Background = Brushes.Transparent;
        }
        btn.BorderThickness = new Thickness(isActive ? 2 : 0, 0, 0, 0);
        btn.SetResourceReference(BorderBrushProperty, "AccentBrush");
        btn.FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal;
    }
}

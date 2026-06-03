using System;
using System.Windows;

namespace ImageConverter;

/// <summary>
/// Main application entry point for the WPF Desktop UI.
/// </summary>
public class App : Application
{
    [STAThread]
    public static void Main()
    {
        var app = new App();
        ThemeAndLocaleManager.Initialize();
        app.Run(new MainWindow());
    }
}

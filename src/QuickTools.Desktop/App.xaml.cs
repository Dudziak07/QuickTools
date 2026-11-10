using System;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using QuickTools.Core.Common;
using QuickTools.Core.Extensions;
using QuickTools.Desktop.ViewModels;

namespace QuickTools.Desktop;

/// <summary>
/// Interaction logic for App.xaml and main WPF application lifecycle.
/// </summary>
public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        TempFileManager.CleanupOrphanedFiles();

        var serviceCollection = new ServiceCollection();
        ConfigureServices(serviceCollection);
        Services = serviceCollection.BuildServiceProvider();

        ThemeAndLocaleManager.Initialize();

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        TempFileManager.CleanupOrphanedFiles();
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddQuickToolsCore();

        // Register ViewModels for MVVM views
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<CompressorViewModel>();
        services.AddTransient<ImageConverterViewModel>();
        services.AddTransient<PdfToolsViewModel>();
    }
}

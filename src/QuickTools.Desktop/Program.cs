using System;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using QuickTools.Core.Common;
using QuickTools.Core.Extensions;

namespace QuickTools.Desktop;

/// <summary>
/// Main application entry point for the WPF Desktop UI with Dependency Injection.
/// </summary>
public class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    [STAThread]
    public static void Main()
    {
        // Purge any temporary files left from previously terminated sessions
        TempFileManager.CleanupOrphanedFiles();

        var serviceCollection = new ServiceCollection();
        ConfigureServices(serviceCollection);
        Services = serviceCollection.BuildServiceProvider();

        var app = new App();
        app.Exit += (_, _) => TempFileManager.CleanupOrphanedFiles();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => TempFileManager.CleanupOrphanedFiles();

        ThemeAndLocaleManager.Initialize();
        app.Run(new MainWindow());
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddQuickToolsCore();
    }
}


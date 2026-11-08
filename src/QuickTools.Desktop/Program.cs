using System;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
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
        var serviceCollection = new ServiceCollection();
        ConfigureServices(serviceCollection);
        Services = serviceCollection.BuildServiceProvider();

        var app = new App();
        ThemeAndLocaleManager.Initialize();
        app.Run(new MainWindow());
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddQuickToolsCore();
    }
}


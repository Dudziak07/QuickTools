using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Services;

namespace QuickTools.Core.Extensions;

/// <summary>
/// Extension methods for registering QuickTools.Core services with Dependency Injection.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds QuickTools.Core processing engines and abstractions to the service collection.
    /// </summary>
    public static IServiceCollection AddQuickToolsCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IPdfService, PdfService>();
        services.TryAddSingleton<IImageService, ImageService>();
        services.TryAddSingleton<IVideoService, VideoService>();
        services.TryAddSingleton<IFileCompressionService, FileCompressionService>();

        return services;
    }
}


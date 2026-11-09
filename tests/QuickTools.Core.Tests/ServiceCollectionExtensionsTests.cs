using Microsoft.Extensions.DependencyInjection;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Extensions;
using QuickTools.Core.Services;
using Xunit;

namespace QuickTools.Core.Tests;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddQuickToolsCore_RegistersAllRequiredServices()
    {
        var services = new ServiceCollection();
        services.AddQuickToolsCore();

        Assert.Contains(services, s => s.ServiceType == typeof(IPdfService) && s.ImplementationType == typeof(PdfService));
        Assert.Contains(services, s => s.ServiceType == typeof(IImageService) && s.ImplementationType == typeof(ImageService));
        Assert.Contains(services, s => s.ServiceType == typeof(IVideoService) && s.ImplementationType == typeof(VideoService));
        Assert.Contains(services, s => s.ServiceType == typeof(IFileCompressionService) && s.ImplementationType == typeof(FileCompressionService));
    }
}

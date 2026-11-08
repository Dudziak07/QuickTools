using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ImageMagick;
using QuickTools.Core.Common;
using QuickTools.Core.Models;
using QuickTools.Core.Services;
using Xunit;

namespace QuickTools.Core.Tests;

public class ImageServiceTests : IDisposable
{
    private readonly ImageService _imageService;
    private readonly string _testDir;

    public ImageServiceTests()
    {
        _imageService = new ImageService();
        _testDir = Path.Combine(TempFileManager.GetTempDirectory(), $"tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_testDir))
        {
            try { Directory.Delete(_testDir, true); } catch { }
        }
    }

    [Fact]
    public void SupportedExtensions_ContainsStandardFormats()
    {
        var supported = _imageService.SupportedExtensions;

        Assert.Contains(".jpg", supported);
        Assert.Contains(".jpeg", supported);
        Assert.Contains(".png", supported);
        Assert.Contains(".webp", supported);
        Assert.Contains(".bmp", supported);
        Assert.Contains(".gif", supported);
        Assert.Contains(".tiff", supported);
    }

    [Fact]
    public async Task ConvertBatchAsync_ConvertsPngToWebPAndJpeg()
    {
        // 1. Arrange: create a small test PNG image
        string inputPng = Path.Combine(_testDir, "sample.png");
        using (var image = new MagickImage(MagickColors.SteelBlue, 32, 32))
        {
            image.Format = MagickFormat.Png;
            image.Write(inputPng);
        }

        string outputDir = Path.Combine(_testDir, "out");
        Directory.CreateDirectory(outputDir);

        // 2. Act: Convert to WebP
        await _imageService.ConvertBatchAsync(new[] { inputPng }, outputDir, MagickFormat.WebP);

        // 3. Assert
        string expectedWebp = Path.Combine(outputDir, "sample.webp");
        Assert.True(File.Exists(expectedWebp));
        Assert.True(new FileInfo(expectedWebp).Length > 0);

        // Act: Convert to JPEG
        await _imageService.ConvertBatchAsync(new[] { inputPng }, outputDir, MagickFormat.Jpg);
        string expectedJpg = Path.Combine(outputDir, "sample.jpg");
        Assert.True(File.Exists(expectedJpg));
        Assert.True(new FileInfo(expectedJpg).Length > 0);
    }

    [Fact]
    public async Task CompressImageAsync_CompressesImageSuccessfully()
    {
        // 1. Arrange
        string inputPng = Path.Combine(_testDir, "compress_sample.png");
        using (var image = new MagickImage(MagickColors.Crimson, 64, 64))
        {
            image.Format = MagickFormat.Png;
            image.Write(inputPng);
        }

        string outputPng = Path.Combine(_testDir, "compressed.png");
        var options = new CompressionOptions
        {
            CompressionRatio = 80,
            StripMetadata = true
        };

        // 2. Act
        var result = await _imageService.CompressImageAsync(inputPng, outputPng, options);

        // 3. Assert
        Assert.True(result.IsSuccess);
        Assert.True(File.Exists(outputPng));
        Assert.Equal(inputPng, result.SourcePath);
        Assert.Equal(outputPng, result.DestinationPath);
        Assert.True(result.OriginalSizeBytes > 0);
        Assert.True(result.CompressedSizeBytes > 0);
    }

    [Fact]
    public async Task CompressImageAsync_ThrowsWhenFileNotFound()
    {
        string nonExistent = Path.Combine(_testDir, "missing.png");
        string dest = Path.Combine(_testDir, "out.png");

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            _imageService.CompressImageAsync(nonExistent, dest, new CompressionOptions()));
    }

    [Fact]
    public async Task ConvertBatchAsync_ThrowsWhenSourceFilesEmpty()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _imageService.ConvertBatchAsync(Array.Empty<string>(), _testDir, MagickFormat.Png));
    }
}

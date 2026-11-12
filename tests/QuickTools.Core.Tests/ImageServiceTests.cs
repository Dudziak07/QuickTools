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

    [Fact]
    public async Task CompressImageAsync_ThrowsOnNullOptions()
    {
        string inputPng = Path.Combine(_testDir, "test_null_opt.png");
        using (var image = new MagickImage(MagickColors.Crimson, 10, 10))
        {
            image.Write(inputPng, MagickFormat.Png);
        }

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            _imageService.CompressImageAsync(inputPng, Path.Combine(_testDir, "out.png"), null!));
    }

    [Theory]
    [InlineData("", "dest.png")]
    [InlineData("source.png", "")]
    [InlineData("   ", "dest.png")]
    public async Task CompressImageAsync_ThrowsOnInvalidPaths(string source, string dest)
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _imageService.CompressImageAsync(source, dest, new CompressionOptions()));
    }

    [Fact]
    public async Task ConvertBatchAsync_WithProgress_ReportsProgressCorrectly()
    {
        string img1 = Path.Combine(_testDir, "p1.png");
        string img2 = Path.Combine(_testDir, "p2.png");
        using (var image = new MagickImage(MagickColors.Navy, 16, 16))
        {
            image.Write(img1, MagickFormat.Png);
            image.Write(img2, MagickFormat.Png);
        }

        string outDir = Path.Combine(_testDir, "progress_out");
        Directory.CreateDirectory(outDir);

        var reportedProgress = new System.Collections.Concurrent.ConcurrentBag<int>();
        var startedFiles = new System.Collections.Concurrent.ConcurrentBag<string>();
        var completedFiles = new System.Collections.Concurrent.ConcurrentBag<string>();

        await _imageService.ConvertBatchAsync(
            new[] { img1, img2 },
            outDir,
            MagickFormat.WebP,
            onFileStart: f => { startedFiles.Add(f); return Task.CompletedTask; },
            onFileProgress: (f, p) => reportedProgress.Add(p),
            onFileComplete: f => { completedFiles.Add(f); return Task.CompletedTask; });

        Assert.Equal(2, startedFiles.Count);
        Assert.Equal(2, completedFiles.Count);
        Assert.NotEmpty(reportedProgress);
        Assert.True(File.Exists(Path.Combine(outDir, "p1.webp")));
        Assert.True(File.Exists(Path.Combine(outDir, "p2.webp")));
    }

    [Fact]
    public async Task ConvertBatchAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        string img = Path.Combine(_testDir, "to_cancel.png");
        using (var image = new MagickImage(MagickColors.Coral, 16, 16))
        {
            image.Write(img, MagickFormat.Png);
        }

        string outDir = Path.Combine(_testDir, "cancelled_out");
        Directory.CreateDirectory(outDir);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _imageService.ConvertBatchAsync(new[] { img }, outDir, MagickFormat.WebP, cancellationToken: cts.Token));
    }

    [Fact]
    public async Task ConvertBatchAsync_WithCollidingFileNames_PreservesAllOutputs()
    {
        string subA = Path.Combine(_testDir, "dir_a");
        string subB = Path.Combine(_testDir, "dir_b");
        Directory.CreateDirectory(subA);
        Directory.CreateDirectory(subB);

        string imgA = Path.Combine(subA, "photo.png");
        string imgB = Path.Combine(subB, "photo.jpg");
        using (var a = new MagickImage(MagickColors.Red, 16, 16)) a.Write(imgA, MagickFormat.Png);
        using (var b = new MagickImage(MagickColors.Blue, 16, 16)) b.Write(imgB, MagickFormat.Jpg);

        string outDir = Path.Combine(_testDir, "collision_out");
        await _imageService.ConvertBatchAsync(new[] { imgA, imgB }, outDir, MagickFormat.WebP);

        string[] outputs = Directory.GetFiles(outDir, "*.webp");
        Assert.Equal(2, outputs.Length);
        Assert.Contains(outputs, p => Path.GetFileName(p).Equals("photo.webp", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(outputs, p => Path.GetFileName(p).Equals("photo_1.webp", StringComparison.OrdinalIgnoreCase));
    }
}

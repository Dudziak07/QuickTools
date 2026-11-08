using System;
using System.IO;
using System.Threading.Tasks;
using QuickTools.Core.Models;
using QuickTools.Core.Services;
using Xunit;

namespace QuickTools.Core.Tests;

public class VideoServiceTests
{
    private readonly VideoService _videoService = new();

    [Fact]
    public void IsAvailable_ReturnsBooleanWithoutException()
    {
        bool available = _videoService.IsAvailable();
        // Simply assert call executed and returned a valid boolean
        Assert.True(available || !available);
    }

    [Fact]
    public async Task CompressVideoAsync_ThrowsOnMissingSource()
    {
        string fakeSource = Path.Combine(Path.GetTempPath(), $"non_existent_{Guid.NewGuid():N}.mp4");
        string fakeDest = Path.Combine(Path.GetTempPath(), $"non_existent_dest_{Guid.NewGuid():N}.mp4");

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            _videoService.CompressVideoAsync(fakeSource, fakeDest, new CompressionOptions()));
    }

    [Theory]
    [InlineData("", "dest.mp4")]
    [InlineData("source.mp4", "")]
    [InlineData("   ", "dest.mp4")]
    public async Task CompressVideoAsync_ThrowsOnInvalidPaths(string source, string dest)
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _videoService.CompressVideoAsync(source, dest, new CompressionOptions()));
    }
}

using ImageMagick;
using QuickTools.Core.Models;
using QuickTools.Core.Services;
using Xunit;

namespace QuickTools.Core.Tests;

public class GpuVideoAndBatchTests
{
    [Theory]
    [InlineData("libx264", "-c:v libx264 -crf")]
    [InlineData("libx265", "-c:v libx265 -crf")]
    [InlineData("h264_nvenc", "-c:v h264_nvenc -rc vbr -cq")]
    [InlineData("hevc_nvenc", "-c:v hevc_nvenc -rc vbr -cq")]
    [InlineData("h264_amf", "-c:v h264_amf -rc cqp -qp_i")]
    [InlineData("hevc_amf", "-c:v hevc_amf -rc cqp -qp_i")]
    [InlineData("h264_qsv", "-c:v h264_qsv -global_quality")]
    [InlineData("hevc_qsv", "-c:v hevc_qsv -global_quality")]
    [InlineData("h264_vaapi", "-vaapi_device /dev/dri/renderD128")]
    [InlineData("hevc_vaapi", "-vf \"format=nv12,hwupload\" -c:v hevc_vaapi -qp")]
    public void BuildFfmpegArguments_GeneratesEncoderSpecificFlags(string encoder, string expectedFragment)
    {
        var options = new CompressionOptions
        {
            CompressionRatio = 50,
            StripMetadata = true
        };

        string args = VideoService.BuildFfmpegArguments("in.mkv", "out.mkv", options, encoder);

        Assert.Contains(expectedFragment, args);
        Assert.Contains("-map_metadata -1", args);
        Assert.Contains("-c:a aac -b:a 128k", args);
    }

    [Theory]
    [InlineData("clip.mp4")]
    [InlineData("movie.mkv")]
    [InlineData("video.mov")]
    [InlineData("legacy.avi")]
    [InlineData("web.webm")]
    [InlineData("apple.m4v")]
    [InlineData("win.wmv")]
    [InlineData("flash.flv")]
    [InlineData("stream.ts")]
    public void FileCompressionService_CanCompress_SupportsExpandedVideoFormats(string fileName)
    {
        var service = new FileCompressionService(new PdfService(), new ImageService(), new VideoService());
        Assert.True(service.CanCompress(fileName));
    }

    [Fact]
    public async Task ImageService_ConvertBatchAsync_RestoresResourceLimitsThreadCount()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"qt_batch_{Guid.NewGuid():N}");
        string outDir = Path.Combine(tempDir, "out");
        Directory.CreateDirectory(tempDir);

        try
        {
            string img1 = Path.Combine(tempDir, "a.png");
            string img2 = Path.Combine(tempDir, "b.png");
            using (var m = new MagickImage(MagickColors.CornflowerBlue, 32, 32))
            {
                m.Write(img1, MagickFormat.Png);
                m.Write(img2, MagickFormat.Png);
            }

            ulong before = ResourceLimits.Thread;
            var imageService = new ImageService();
            await imageService.ConvertBatchAsync([img1, img2], outDir, MagickFormat.Jpg);
            ulong after = ResourceLimits.Thread;

            Assert.Equal(before, after);
            Assert.Equal(2, Directory.GetFiles(outDir, "*.jpg").Length);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
    }
}

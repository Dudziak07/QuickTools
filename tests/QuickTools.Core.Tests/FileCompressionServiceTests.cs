using QuickTools.Core.Models;
using QuickTools.Core.Services;
using Xunit;

namespace QuickTools.Core.Tests;

public class FileCompressionServiceTests : IDisposable
{
    private readonly FileCompressionService _sut;
    private readonly string _tempDir;

    public FileCompressionServiceTests()
    {
        var pdf = new PdfService();
        var img = new ImageService();
        var vid = new VideoService();
        _sut = new FileCompressionService(pdf, img, vid);

        _tempDir = Path.Combine(Path.GetTempPath(), $"quicktools_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            try { Directory.Delete(_tempDir, true); } catch { }
        }
        GC.SuppressFinalize(this);
    }

    [Theory]
    [InlineData("document.pdf", true)]
    [InlineData("image.png", true)]
    [InlineData("photo.jpg", true)]
    [InlineData("graphic.svg", true)]
    [InlineData("spreadsheet.xlsx", true)]
    [InlineData("notes.docx", true)]
    [InlineData("presentation.pptx", true)]
    [InlineData("data.json", true)]
    [InlineData("config.xml", true)]
    [InlineData("video.mp4", true)]
    [InlineData("app.exe", false)]
    [InlineData("archive.zip", false)]
    [InlineData("script.ps1", false)]
    [InlineData("", false)]
    public void CanCompress_ValidatesFormatSupportAccurately(string fileName, bool expected)
    {
        bool result = _sut.CanCompress(fileName);
        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task CompressAsync_JsonFile_RemovesWhitespaceLosslessly()
    {
        string source = Path.Combine(_tempDir, "input.json");
        string dest = Path.Combine(_tempDir, "output.json");

        string formattedJson = """
            {
                "name": "QuickTools",
                "version": 1.0,
                "items": [
                    1,
                    2,
                    3
                ]
            }
            """;
        await File.WriteAllTextAsync(source, formattedJson);

        var result = await _sut.CompressAsync(source, dest, new CompressionOptions());

        Assert.True(result.IsSuccess);
        Assert.True(File.Exists(dest));
        string compressedContent = await File.ReadAllTextAsync(dest);
        Assert.False(compressedContent.Contains('\n'));
        Assert.True(result.OriginalSizeBytes > result.CompressedSizeBytes);
    }

    [Fact]
    public async Task CompressAsync_SvgFile_StripsMetadataAndComments()
    {
        string source = Path.Combine(_tempDir, "test.svg");
        string dest = Path.Combine(_tempDir, "out.svg");

        string rawSvg = """
            <?xml version="1.0" encoding="utf-8"?>
            <!-- Created with Inkscape -->
            <svg xmlns="http://www.w3.org/2000/svg" xmlns:inkscape="http://www.inkscape.org/namespaces/inkscape" width="100" height="100">
                <metadata>
                    <author>Test</author>
                </metadata>
                <circle cx="50" cy="50" r="40" fill="red" inkscape:label="circle" />
            </svg>
            """;
        await File.WriteAllTextAsync(source, rawSvg);

        var result = await _sut.CompressAsync(source, dest, new CompressionOptions { StripMetadata = true });

        Assert.True(result.IsSuccess);
        Assert.True(File.Exists(dest));
        string compressedContent = await File.ReadAllTextAsync(dest);
        Assert.DoesNotContain("Created with Inkscape", compressedContent);
        Assert.DoesNotContain("<metadata>", compressedContent);
        Assert.DoesNotContain("inkscape:label", compressedContent);
    }

    [Fact]
    public async Task CompressAsync_NonExistentFile_ThrowsFileNotFoundException()
    {
        string nonExistent = Path.Combine(_tempDir, "does_not_exist.png");
        string dest = Path.Combine(_tempDir, "out.png");

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            _sut.CompressAsync(nonExistent, dest, new CompressionOptions()));
    }
}


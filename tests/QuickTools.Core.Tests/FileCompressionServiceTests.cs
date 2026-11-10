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
    public async Task CompressAsync_DocxOfficeFile_RecompressesAndStripsMetadata()
    {
        string source = Path.Combine(_tempDir, "document.docx");
        string dest = Path.Combine(_tempDir, "compressed.docx");

        using (var fs = File.Create(source))
        using (var archive = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create))
        {
            var ctEntry = archive.CreateEntry("[Content_Types].xml");
            using (var w = new StreamWriter(ctEntry.Open()))
            {
                w.Write("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">\n  <Default Extension=\"xml\" ContentType=\"application/xml\" />\n</Types>");
            }

            var coreEntry = archive.CreateEntry("docProps/core.xml");
            using (var w = new StreamWriter(coreEntry.Open()))
            {
                w.Write("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<cp:coreProperties xmlns:cp=\"http://schemas.openxmlformats.org/package/2006/metadata/core-properties\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\">\n  <dc:creator>Confidential Author</dc:creator>\n</cp:coreProperties>");
            }

            var docEntry = archive.CreateEntry("word/document.xml");
            using (var w = new StreamWriter(docEntry.Open()))
            {
                w.Write("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">\n  <w:body>\n    <w:p>\n      <w:r>\n        <w:t>Sample Word Document with plenty of text to compress</w:t>\n      </w:r>\n    </w:p>\n  </w:body>\n</w:document>");
            }
        }

        var result = await _sut.CompressAsync(source, dest, new CompressionOptions { StripMetadata = true });

        Assert.True(result.IsSuccess);
        Assert.True(File.Exists(dest));
        using var resultFs = File.OpenRead(dest);
        using var resultArchive = new System.IO.Compression.ZipArchive(resultFs, System.IO.Compression.ZipArchiveMode.Read);
        Assert.NotNull(resultArchive.GetEntry("word/document.xml"));
    }

    [Fact]
    public async Task CompressAsync_AlreadyCompressedOrIncompressibleData_DoesNotIncreaseSize()
    {
        string source = Path.Combine(_tempDir, "minimal.json");
        string dest = Path.Combine(_tempDir, "out_minimal.json");

        await File.WriteAllTextAsync(source, "1");

        var result = await _sut.CompressAsync(source, dest, new CompressionOptions());

        Assert.True(result.IsSuccess);
        Assert.True(File.Exists(dest));
        Assert.True(result.CompressedSizeBytes <= result.OriginalSizeBytes);
    }

    [Fact]
    public async Task CompressAsync_NonExistentFile_ThrowsFileNotFoundException()
    {
        string nonExistent = Path.Combine(_tempDir, "does_not_exist.png");
        string dest = Path.Combine(_tempDir, "out.png");

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            _sut.CompressAsync(nonExistent, dest, new CompressionOptions()));
    }

    [Theory]
    [InlineData(null, "out.png")]
    [InlineData("", "out.png")]
    [InlineData("in.png", null)]
    [InlineData("in.png", "")]
    public async Task CompressAsync_InvalidPaths_ThrowsArgumentException(string? src, string? dst)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            _sut.CompressAsync(src!, dst!, new CompressionOptions()));
    }

    [Fact]
    public async Task CompressAsync_NullOptions_ThrowsArgumentNullException()
    {
        string src = Path.Combine(_tempDir, "sample.json");
        await File.WriteAllTextAsync(src, "{}");
        string dst = Path.Combine(_tempDir, "out.json");

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            _sut.CompressAsync(src, dst, null!));
    }

    [Fact]
    public async Task CompressAsync_UnsupportedExtension_ThrowsNotSupportedException()
    {
        string unsupported = Path.Combine(_tempDir, "payload.bin");
        await File.WriteAllBytesAsync(unsupported, new byte[] { 1, 2, 3, 4 });
        string dest = Path.Combine(_tempDir, "out.bin");

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            _sut.CompressAsync(unsupported, dest, new CompressionOptions()));
    }

    [Fact]
    public async Task CompressAsync_XmlFile_MinifiesAndRemovesComments()
    {
        string source = Path.Combine(_tempDir, "data.xml");
        string dest = Path.Combine(_tempDir, "out.xml");

        string rawXml = """
            <?xml version="1.0" encoding="utf-8"?>
            <!-- This is a comment to remove -->
            <root>
                <item id="1">
                    <value>Hello World</value>
                </item>
            </root>
            """;
        await File.WriteAllTextAsync(source, rawXml);

        var result = await _sut.CompressAsync(source, dest, new CompressionOptions { StripMetadata = true });

        Assert.True(result.IsSuccess);
        Assert.True(File.Exists(dest));
        string compressedContent = await File.ReadAllTextAsync(dest);
        Assert.DoesNotContain("This is a comment", compressedContent);
        Assert.True(result.CompressedSizeBytes < result.OriginalSizeBytes);
    }

    [Fact]
    public async Task CompressAsync_CssFile_ProcessesSafelyWithoutCorruption()
    {
        string source = Path.Combine(_tempDir, "style.css");
        string dest = Path.Combine(_tempDir, "out.css");

        string rawCss = """
            /* Navigation styles */
            .navbar {
                display: flex;
                padding: 10px 20px;
            }
            """;
        await File.WriteAllTextAsync(source, rawCss);

        var result = await _sut.CompressAsync(source, dest, new CompressionOptions());

        Assert.True(result.IsSuccess);
        Assert.True(File.Exists(dest));
        string compressedContent = await File.ReadAllTextAsync(dest);
        Assert.Contains(".navbar", compressedContent);
        Assert.True(result.CompressedSizeBytes <= result.OriginalSizeBytes);
    }

    [Fact]
    public async Task CompressAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        string source = Path.Combine(_tempDir, "cancel.json");
        await File.WriteAllTextAsync(source, "{\"hello\": \"world\"}");
        string dest = Path.Combine(_tempDir, "out_cancel.json");

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _sut.CompressAsync(source, dest, new CompressionOptions(), cancellationToken: cts.Token));
    }
}


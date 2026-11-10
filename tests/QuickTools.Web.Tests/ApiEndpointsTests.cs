using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ImageMagick;
using Microsoft.AspNetCore.Mvc.Testing;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using Xunit;

namespace QuickTools.Web.Tests;

public class ApiEndpointsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public ApiEndpointsTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    private static byte[] CreateSamplePdfBytes(int pages = 2)
    {
        using var doc = new PdfDocument();
        for (int i = 0; i < pages; i++)
        {
            var page = doc.AddPage();
            page.Width = XUnit.FromPoint(400);
            page.Height = XUnit.FromPoint(600);
        }
        using var ms = new MemoryStream();
        doc.Save(ms);
        return ms.ToArray();
    }

    private static byte[] CreateSampleImageBytes(MagickFormat format = MagickFormat.Png)
    {
        using var img = new MagickImage(MagickColors.DeepSkyBlue, 20, 20);
        using var ms = new MemoryStream();
        img.Write(ms, format);
        return ms.ToArray();
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsHealthyStatus()
    {
        var response = await _client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        string json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        Assert.Equal("healthy", doc.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task OpenApiAndScalarEndpoints_ReturnSuccess()
    {
        var openApiResponse = await _client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, openApiResponse.StatusCode);
        Assert.Equal("application/json", openApiResponse.Content.Headers.ContentType?.MediaType);

        var scalarResponse = await _client.GetAsync("/scalar/v1");
        Assert.Equal(HttpStatusCode.OK, scalarResponse.StatusCode);
    }

    [Fact]
    public async Task Compress_NoFile_ReturnsBadRequest()
    {
        using var content = new MultipartFormDataContent();
        var response = await _client.PostAsync("/api/compress", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Compress_ValidSvgFile_ReturnsCompressedFile()
    {
        string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"50\" height=\"50\"><rect width=\"50\" height=\"50\"/></svg>";
        using var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(svg));
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("image/svg+xml");
        content.Add(fileContent, "file", "icon.svg");

        var response = await _client.PostAsync("/api/compress", content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        byte[] bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.NotEmpty(bytes);
    }

    [Fact]
    public async Task CompressBatch_MultipleFiles_ReturnsZipArchive()
    {
        string svg1 = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"20\" height=\"20\"><circle cx=\"10\" cy=\"10\" r=\"10\"/></svg>";
        string svg2 = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"30\" height=\"30\"><circle cx=\"15\" cy=\"15\" r=\"15\"/></svg>";

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(svg1)), "files", "item1.svg");
        content.Add(new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(svg2)), "files", "item2.svg");

        var response = await _client.PostAsync("/api/compress/batch", content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);

        byte[] zipBytes = await response.Content.ReadAsByteArrayAsync();
        using var ms = new MemoryStream(zipBytes);
        using var archive = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.Equal(2, archive.Entries.Count);
        Assert.Contains(archive.Entries, e => e.Name.Contains("item1_compressed"));
        Assert.Contains(archive.Entries, e => e.Name.Contains("item2_compressed"));
    }

    [Fact]
    public async Task Convert_ValidImage_ReturnsConvertedFile()
    {
        byte[] pngBytes = CreateSampleImageBytes(MagickFormat.Png);

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pngBytes), "file", "test.png");
        content.Add(new StringContent("Jpg"), "targetFormat");

        var response = await _client.PostAsync("/api/convert", content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        byte[] resultBytes = await response.Content.ReadAsByteArrayAsync();
        Assert.NotEmpty(resultBytes);
    }

    [Fact]
    public async Task ConvertBatch_MultipleImages_ReturnsZipArchive()
    {
        byte[] img1 = CreateSampleImageBytes(MagickFormat.Png);
        byte[] img2 = CreateSampleImageBytes(MagickFormat.Png);

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(img1), "files", "photo1.png");
        content.Add(new ByteArrayContent(img2), "files", "photo2.png");
        content.Add(new StringContent("WebP"), "targetFormat");

        var response = await _client.PostAsync("/api/convert/batch", content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);

        byte[] zipBytes = await response.Content.ReadAsByteArrayAsync();
        using var ms = new MemoryStream(zipBytes);
        using var archive = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.Equal(2, archive.Entries.Count);
    }

    [Fact]
    public async Task PdfMerge_ValidTwoFiles_ReturnsMergedPdf()
    {
        byte[] pdf1 = CreateSamplePdfBytes(1);
        byte[] pdf2 = CreateSamplePdfBytes(2);

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pdf1), "files", "doc1.pdf");
        content.Add(new ByteArrayContent(pdf2), "files", "doc2.pdf");

        var response = await _client.PostAsync("/api/pdf/merge", content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);

        byte[] mergedBytes = await response.Content.ReadAsByteArrayAsync();
        Assert.NotEmpty(mergedBytes);
    }

    [Fact]
    public async Task PdfExtract_ValidPageRange_ReturnsExtractedPdf()
    {
        byte[] pdf = CreateSamplePdfBytes(3);

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pdf), "file", "doc.pdf");
        content.Add(new StringContent("1-2"), "pageRange");

        var response = await _client.PostAsync("/api/pdf/extract", content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task PdfInsert_ValidFile_ReturnsModifiedPdf()
    {
        byte[] pdf = CreateSamplePdfBytes(2);

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pdf), "file", "doc.pdf");
        content.Add(new StringContent("1"), "afterPage");

        var response = await _client.PostAsync("/api/pdf/insert", content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task PdfRotate_ValidAngle_ReturnsRotatedPdf()
    {
        byte[] pdf = CreateSamplePdfBytes(1);

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pdf), "file", "doc.pdf");
        content.Add(new StringContent("90"), "angle");

        var response = await _client.PostAsync("/api/pdf/rotate", content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task PdfEncrypt_ValidPassword_ReturnsEncryptedPdf()
    {
        byte[] pdf = CreateSamplePdfBytes(1);

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pdf), "files", "secret.pdf");
        content.Add(new StringContent("StrongPass123!"), "password");

        var response = await _client.PostAsync("/api/pdf/encrypt", content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task PdfImagesToPdf_ValidImages_ReturnsPdf()
    {
        byte[] img1 = CreateSampleImageBytes(MagickFormat.Png);
        byte[] img2 = CreateSampleImageBytes(MagickFormat.Png);

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(img1), "files", "img1.png");
        content.Add(new ByteArrayContent(img2), "files", "img2.png");

        var response = await _client.PostAsync("/api/pdf/images-to-pdf", content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task PdfSplit_ValidFile_ReturnsZipArchive()
    {
        byte[] pdf = CreateSamplePdfBytes(3);

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pdf), "file", "multi.pdf");
        content.Add(new StringContent("1"), "pagesPerSplit");

        var response = await _client.PostAsync("/api/pdf/split", content);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);

        byte[] zipBytes = await response.Content.ReadAsByteArrayAsync();
        using var ms = new MemoryStream(zipBytes);
        using var archive = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.Equal(3, archive.Entries.Count);
    }

    [Fact]
    public async Task PdfDecrypt_ValidEncryptedPdf_ReturnsDecryptedPdf()
    {
        byte[] pdf = CreateSamplePdfBytes(2);

        // First encrypt it
        using var encContent = new MultipartFormDataContent();
        encContent.Add(new ByteArrayContent(pdf), "files", "to_encrypt.pdf");
        encContent.Add(new StringContent("MySecretPass!"), "password");
        var encResponse = await _client.PostAsync("/api/pdf/encrypt", encContent);
        Assert.Equal(HttpStatusCode.OK, encResponse.StatusCode);
        byte[] encBytes = await encResponse.Content.ReadAsByteArrayAsync();

        // Now decrypt it
        using var decContent = new MultipartFormDataContent();
        decContent.Add(new ByteArrayContent(encBytes), "files", "encrypted.pdf");
        decContent.Add(new StringContent("MySecretPass!"), "password");
        var decResponse = await _client.PostAsync("/api/pdf/decrypt", decContent);

        Assert.Equal(HttpStatusCode.OK, decResponse.StatusCode);
        Assert.Equal("application/pdf", decResponse.Content.Headers.ContentType?.MediaType);
        byte[] decBytes = await decResponse.Content.ReadAsByteArrayAsync();
        Assert.NotEmpty(decBytes);
    }

    [Fact]
    public async Task PdfToImages_PdfWithEmbeddedImage_ReturnsImages()
    {
        // Generate a PDF with an image using images-to-pdf endpoint
        byte[] img = CreateSampleImageBytes(MagickFormat.Png);
        using var imgPdfContent = new MultipartFormDataContent();
        imgPdfContent.Add(new ByteArrayContent(img), "files", "photo.png");
        var imgPdfResponse = await _client.PostAsync("/api/pdf/images-to-pdf", imgPdfContent);
        Assert.Equal(HttpStatusCode.OK, imgPdfResponse.StatusCode);
        byte[] pdfBytes = await imgPdfResponse.Content.ReadAsByteArrayAsync();

        // Convert back to images
        using var toImgContent = new MultipartFormDataContent();
        toImgContent.Add(new ByteArrayContent(pdfBytes), "file", "with_photo.pdf");
        toImgContent.Add(new StringContent("Png"), "targetFormat");

        var toImgResponse = await _client.PostAsync("/api/pdf/to-images", toImgContent);
        Assert.Equal(HttpStatusCode.OK, toImgResponse.StatusCode);
        byte[] resultBytes = await toImgResponse.Content.ReadAsByteArrayAsync();
        Assert.NotEmpty(resultBytes);
    }

    [Fact]
    public async Task DirectServerOutput_DestinationDirSpecified_SavesFilesLocallyAndReturnsJson()
    {
        string localDestDir = Path.Combine(Path.GetTempPath(), $"quicktools_direct_{Guid.NewGuid():N}");
        try
        {
            string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"40\"><rect width=\"40\" height=\"40\"/></svg>";
            using var content = new MultipartFormDataContent();
            content.Add(new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(svg)), "file", "direct.svg");
            content.Add(new StringContent(localDestDir), "destinationDir");

            var response = await _client.PostAsync("/api/compress", content);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

            string json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            Assert.True(doc.RootElement.GetProperty("success").GetBoolean());
            Assert.True(doc.RootElement.GetProperty("savedDirectly").GetBoolean());
            Assert.Equal(1, doc.RootElement.GetProperty("fileCount").GetInt32());

            string savedPath = Path.Combine(localDestDir, "direct_compressed.svg");
            Assert.True(File.Exists(savedPath));
        }
        finally
        {
            if (Directory.Exists(localDestDir))
            {
                try { Directory.Delete(localDestDir, true); } catch { }
            }
        }
    }

    [Fact]
    public async Task Compress_EmptyFileContent_ReturnsBadRequest()
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(Array.Empty<byte>()), "file", "empty.svg");

        var response = await _client.PostAsync("/api/compress", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Compress_UnsupportedFormat_ReturnsBadRequest()
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(new byte[] { 1, 2, 3 }), "file", "archive.xyz");

        var response = await _client.PostAsync("/api/compress", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CompressBatch_NoFiles_ReturnsBadRequest()
    {
        using var content = new MultipartFormDataContent();
        var response = await _client.PostAsync("/api/compress/batch", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CompressBatch_OnlyUnsupportedFiles_ReturnsBadRequest()
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(new byte[] { 1, 2 }), "files", "app.exe");
        content.Add(new ByteArrayContent(new byte[] { 3, 4 }), "files", "dump.bin");

        var response = await _client.PostAsync("/api/compress/batch", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Convert_InvalidTargetFormat_ReturnsBadRequest()
    {
        byte[] png = CreateSampleImageBytes(MagickFormat.Png);
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(png), "file", "photo.png");
        content.Add(new StringContent("InvalidFormatXYZ"), "targetFormat");

        var response = await _client.PostAsync("/api/convert", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Convert_UnsupportedSourceFormat_ReturnsBadRequest()
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(new byte[] { 1, 2, 3 }), "file", "document.docx");
        content.Add(new StringContent("WebP"), "targetFormat");

        var response = await _client.PostAsync("/api/convert", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PdfMerge_FewerThanTwoFiles_ReturnsBadRequest()
    {
        byte[] pdf = CreateSamplePdfBytes(1);
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pdf), "files", "single.pdf");

        var response = await _client.PostAsync("/api/pdf/merge", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PdfExtract_MissingPageRange_ReturnsBadRequest()
    {
        byte[] pdf = CreateSamplePdfBytes(2);
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pdf), "file", "doc.pdf");

        var response = await _client.PostAsync("/api/pdf/extract", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PdfInsert_InvalidPageNumber_ReturnsBadRequest()
    {
        byte[] pdf = CreateSamplePdfBytes(2);
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pdf), "file", "doc.pdf");
        content.Add(new StringContent("-1"), "afterPage");

        var response = await _client.PostAsync("/api/pdf/insert", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(45)]
    [InlineData(120)]
    [InlineData(0)]
    public async Task PdfRotate_InvalidAngle_ReturnsBadRequest(int angle)
    {
        byte[] pdf = CreateSamplePdfBytes(1);
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pdf), "file", "doc.pdf");
        content.Add(new StringContent(angle.ToString()), "angle");

        var response = await _client.PostAsync("/api/pdf/rotate", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task PdfEncrypt_EmptyPassword_ReturnsBadRequest(string pwd)
    {
        byte[] pdf = CreateSamplePdfBytes(1);
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pdf), "files", "doc.pdf");
        content.Add(new StringContent(pwd), "password");

        var response = await _client.PostAsync("/api/pdf/encrypt", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task PdfSplit_InvalidPagesPerSplit_ReturnsBadRequest(int pages)
    {
        byte[] pdf = CreateSamplePdfBytes(2);
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pdf), "file", "doc.pdf");
        content.Add(new StringContent(pages.ToString()), "pagesPerSplit");

        var response = await _client.PostAsync("/api/pdf/split", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task PdfDecrypt_EmptyPassword_ReturnsBadRequest(string pwd)
    {
        byte[] pdf = CreateSamplePdfBytes(1);
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(pdf), "files", "doc.pdf");
        content.Add(new StringContent(pwd), "password");

        var response = await _client.PostAsync("/api/pdf/decrypt", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ConcurrentRequests_ProcessedGracefully()
    {
        var tasks = Enumerable.Range(0, 10).Select(_ => _client.GetAsync("/api/health")).ToList();
        var responses = await Task.WhenAll(tasks);

        foreach (var resp in responses)
        {
            Assert.True(resp.StatusCode == HttpStatusCode.OK || resp.StatusCode == HttpStatusCode.TooManyRequests);
        }
    }
}

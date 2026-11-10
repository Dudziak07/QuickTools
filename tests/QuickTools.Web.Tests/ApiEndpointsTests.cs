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
}

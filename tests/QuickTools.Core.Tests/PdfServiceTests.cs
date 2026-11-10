using ImageMagick;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using QuickTools.Core.Models;
using QuickTools.Core.Services;
using Xunit;

namespace QuickTools.Core.Tests;

public class PdfServiceTests : IDisposable
{
    private readonly PdfService _sut = new();
    private readonly string _tempDir;

    public PdfServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"quicktools_pdf_tests_{Guid.NewGuid():N}");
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

    private string CreateSamplePdf(string fileName, int pageCount = 3)
    {
        string path = Path.Combine(_tempDir, fileName);
        using var doc = new PdfDocument();
        for (int i = 0; i < pageCount; i++)
        {
            var page = doc.AddPage();
            page.Width = XUnit.FromPoint(595);
            page.Height = XUnit.FromPoint(842);
        }
        doc.Save(path);
        return path;
    }

    [Theory]
    [InlineData("1", new[] { 1 })]
    [InlineData("1-3", new[] { 1, 2, 3 })]
    [InlineData("1-3, 5, 8-10", new[] { 1, 2, 3, 5, 8, 9, 10 })]
    [InlineData("5, 2, 8", new[] { 2, 5, 8 })]
    [InlineData("1-3, 2-4", new[] { 1, 2, 3, 4 })]
    public void ParsePageRange_ValidInputs_ReturnsSortedDistinctPages(string input, int[] expected)
    {
        var result = _sut.ParsePageRange(input);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("5-2", new[] { 2, 3, 4, 5 })]
    [InlineData(" 1 - 3 ,  5 ", new[] { 1, 2, 3, 5 })]
    [InlineData("1, 2, , 3,", new[] { 1, 2, 3 })]
    public void ParsePageRange_UnusualFormatting_NormalizesCorrectly(string input, int[] expected)
    {
        var result = _sut.ParsePageRange(input);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("foo-bar")]
    public void ParsePageRange_InvalidOrEmptyInput_ReturnsEmptyList(string input)
    {
        var result = _sut.ParsePageRange(input);
        Assert.Empty(result);
    }

    [Fact]
    public async Task MergeAsync_WithLessThanTwoFiles_ThrowsArgumentException()
    {
        var files = new List<string> { "single.pdf" };
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.MergeAsync(files, "out.pdf"));
    }

    [Fact]
    public async Task MergeAsync_CombinesMultipleDocuments_PreservesTotalPageCount()
    {
        string pdf1 = CreateSamplePdf("doc1.pdf", 2);
        string pdf2 = CreateSamplePdf("doc2.pdf", 3);
        string output = Path.Combine(_tempDir, "merged.pdf");

        await _sut.MergeAsync(new[] { pdf1, pdf2 }, output);

        Assert.True(File.Exists(output));
        using var resultDoc = PdfReader.Open(output, PdfDocumentOpenMode.Import);
        Assert.Equal(5, resultDoc.PageCount);
    }

    [Fact]
    public async Task ExtractPagesAsync_WithEmptyPageRange_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.ExtractPagesAsync("in.pdf", "out.pdf", ""));
    }

    [Fact]
    public async Task ExtractPagesAsync_ValidPageRange_ExtractsExpectedPages()
    {
        string input = CreateSamplePdf("to_extract.pdf", 5);
        string output = Path.Combine(_tempDir, "extracted.pdf");

        await _sut.ExtractPagesAsync(input, output, "2, 4-5");

        Assert.True(File.Exists(output));
        using var resultDoc = PdfReader.Open(output, PdfDocumentOpenMode.Import);
        Assert.Equal(3, resultDoc.PageCount);
    }

    [Fact]
    public async Task InsertBlankPageAsync_WithNegativePage_ThrowsArgumentOutOfRangeException()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _sut.InsertBlankPageAsync("in.pdf", "out.pdf", -1));
    }

    [Fact]
    public async Task InsertBlankPageAsync_AfterPageOne_IncreasesPageCount()
    {
        string input = CreateSamplePdf("insert_test.pdf", 2);
        string output = Path.Combine(_tempDir, "inserted.pdf");

        await _sut.InsertBlankPageAsync(input, output, 1);

        Assert.True(File.Exists(output));
        using var resultDoc = PdfReader.Open(output, PdfDocumentOpenMode.Import);
        Assert.Equal(3, resultDoc.PageCount);
    }

    [Fact]
    public async Task InsertBlankPageAsync_AtPageZero_InsertsPageAtBeginning()
    {
        string input = CreateSamplePdf("insert_zero.pdf", 2);
        string output = Path.Combine(_tempDir, "inserted_zero.pdf");

        await _sut.InsertBlankPageAsync(input, output, 0);

        Assert.True(File.Exists(output));
        using var resultDoc = PdfReader.Open(output, PdfDocumentOpenMode.Import);
        Assert.Equal(3, resultDoc.PageCount);
    }

    [Fact]
    public async Task RotatePagesAsync_Clockwise90_RotatesAllPages()
    {
        string input = CreateSamplePdf("rotate_all.pdf", 2);
        string output = Path.Combine(_tempDir, "rotated_all.pdf");

        await _sut.RotatePagesAsync(input, output, PdfRotationAngle.Degrees90, "all");

        Assert.True(File.Exists(output));
        using var resultDoc = PdfReader.Open(output, PdfDocumentOpenMode.Import);
        Assert.Equal(2, resultDoc.PageCount);
        Assert.Equal(90, resultDoc.Pages[0].Rotate);
        Assert.Equal(90, resultDoc.Pages[1].Rotate);
    }

    [Fact]
    public async Task RotatePagesAsync_SpecificRange_RotatesOnlySelectedPage()
    {
        string input = CreateSamplePdf("rotate_single.pdf", 3);
        string output = Path.Combine(_tempDir, "rotated_single.pdf");

        await _sut.RotatePagesAsync(input, output, PdfRotationAngle.Degrees180, "2");

        Assert.True(File.Exists(output));
        using var resultDoc = PdfReader.Open(output, PdfDocumentOpenMode.Import);
        Assert.Equal(3, resultDoc.PageCount);
        Assert.Equal(0, resultDoc.Pages[0].Rotate);
        Assert.Equal(180, resultDoc.Pages[1].Rotate);
        Assert.Equal(0, resultDoc.Pages[2].Rotate);
    }

    [Fact]
    public async Task EncryptAsync_WithPassword_EnforcesSecuritySettings()
    {
        string input = CreateSamplePdf("to_encrypt.pdf", 2);
        string output = Path.Combine(_tempDir, "encrypted.pdf");

        await _sut.EncryptAsync(input, output, "SecurePassword123");

        Assert.True(File.Exists(output));
        using var resultDoc = PdfReader.Open(output, "SecurePassword123", PdfDocumentOpenMode.Import);
        Assert.Equal(2, resultDoc.PageCount);
    }

    [Fact]
    public async Task ConvertImagesToPdfAsync_ValidImage_GeneratesPdf()
    {
        string imgPath = Path.Combine(_tempDir, "test_input.png");
        using (var image = new MagickImage(MagickColors.RoyalBlue, 150, 150))
        {
            image.Write(imgPath, MagickFormat.Png);
        }

        string output = Path.Combine(_tempDir, "images_to_pdf.pdf");
        await _sut.ConvertImagesToPdfAsync(new[] { imgPath }, output);

        Assert.True(File.Exists(output));
        using var resultDoc = PdfReader.Open(output, PdfDocumentOpenMode.Import);
        Assert.Equal(1, resultDoc.PageCount);
    }

    [Fact]
    public async Task CompressPdfAsync_ValidPdf_ProducesOutput()
    {
        string input = CreateSamplePdf("to_compress.pdf", 3);
        string output = Path.Combine(_tempDir, "compressed.pdf");

        var result = await _sut.CompressPdfAsync(input, output, new CompressionOptions { CompressionRatio = 5 });

        Assert.True(result.IsSuccess);
        Assert.True(File.Exists(output));
    }

    [Fact]
    public async Task SplitPdfAsync_PagesPerSplit1_CreatesIndividualPdfs()
    {
        string input = CreateSamplePdf("to_split.pdf", 3);
        string splitDir = Path.Combine(_tempDir, "split_out_1");

        var files = await _sut.SplitPdfAsync(input, splitDir, 1);

        Assert.Equal(3, files.Count);
        Assert.All(files, f => Assert.True(File.Exists(f)));
        using var part1 = PdfReader.Open(files[0], PdfDocumentOpenMode.Import);
        Assert.Equal(1, part1.PageCount);
    }

    [Fact]
    public async Task SplitPdfAsync_PagesPerSplit2_CreatesChunkedPdfs()
    {
        string input = CreateSamplePdf("to_split_2.pdf", 5);
        string splitDir = Path.Combine(_tempDir, "split_out_2");

        var files = await _sut.SplitPdfAsync(input, splitDir, 2);

        Assert.Equal(3, files.Count);
        using var part1 = PdfReader.Open(files[0], PdfDocumentOpenMode.Import);
        Assert.Equal(2, part1.PageCount);
        using var part3 = PdfReader.Open(files[2], PdfDocumentOpenMode.Import);
        Assert.Equal(1, part3.PageCount);
    }

    [Fact]
    public async Task DecryptAsync_ValidPassword_RemovesEncryption()
    {
        string input = CreateSamplePdf("to_encrypt_then_decrypt.pdf", 2);
        string encrypted = Path.Combine(_tempDir, "encrypted.pdf");
        await _sut.EncryptAsync(input, encrypted, "Secret123");

        string decrypted = Path.Combine(_tempDir, "decrypted.pdf");
        await _sut.DecryptAsync(encrypted, decrypted, "Secret123");

        Assert.True(File.Exists(decrypted));
        using var resultDoc = PdfReader.Open(decrypted, PdfDocumentOpenMode.Import);
        Assert.Equal(2, resultDoc.PageCount);
    }

    [Fact]
    public async Task ConvertPdfToImagesAsync_PdfWithEmbeddedImage_ExtractsSuccessfully()
    {
        string imgPath = Path.Combine(_tempDir, "sample_embed.png");
        using (var image = new MagickImage(MagickColors.Crimson, 60, 60))
        {
            image.Write(imgPath, MagickFormat.Png);
        }

        string pdfWithImg = Path.Combine(_tempDir, "pdf_with_image.pdf");
        await _sut.ConvertImagesToPdfAsync(new[] { imgPath }, pdfWithImg);

        string imagesOutDir = Path.Combine(_tempDir, "extracted_images");
        var resultImages = await _sut.ConvertPdfToImagesAsync(pdfWithImg, imagesOutDir, MagickFormat.Png);

        Assert.NotEmpty(resultImages);
        Assert.True(File.Exists(resultImages[0]));
    }

    [Fact]
    public async Task ConvertPdfToImagesAsync_PdfWithJpegImage_ExtractsSuccessfully()
    {
        string imgPath = Path.Combine(_tempDir, "sample_embed.jpg");
        using (var image = new MagickImage(MagickColors.ForestGreen, 80, 80))
        {
            image.Write(imgPath, MagickFormat.Jpg);
        }

        string pdfWithImg = Path.Combine(_tempDir, "pdf_with_jpeg.pdf");
        await _sut.ConvertImagesToPdfAsync(new[] { imgPath }, pdfWithImg);

        string imagesOutDir = Path.Combine(_tempDir, "extracted_jpegs");
        var resultImages = await _sut.ConvertPdfToImagesAsync(pdfWithImg, imagesOutDir, MagickFormat.Jpg);

        Assert.NotEmpty(resultImages);
        Assert.True(File.Exists(resultImages[0]));
    }

    [Fact]
    public async Task MergeAsync_LessThanTwoFiles_ThrowsArgumentException()
    {
        string p1 = CreateSamplePdf("single_for_merge.pdf", 1);
        string output = Path.Combine(_tempDir, "merged_fail.pdf");

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _sut.MergeAsync(new[] { p1 }, output));
    }

    [Fact]
    public async Task MergeAsync_NonExistentFile_ThrowsFileNotFoundException()
    {
        string p1 = CreateSamplePdf("merge_valid.pdf", 1);
        string missing = Path.Combine(_tempDir, "missing.pdf");
        string output = Path.Combine(_tempDir, "merged_fail2.pdf");

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            _sut.MergeAsync(new[] { p1, missing }, output));
    }

    [Fact]
    public async Task ExtractPagesAsync_NonExistentFile_ThrowsFileNotFoundException()
    {
        string missing = Path.Combine(_tempDir, "missing.pdf");
        string output = Path.Combine(_tempDir, "extracted_fail.pdf");

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            _sut.ExtractPagesAsync(missing, output, "1-2"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("invalid_range")]
    public async Task ExtractPagesAsync_InvalidOrEmptyRange_ThrowsArgumentException(string range)
    {
        string input = CreateSamplePdf("to_extract_fail.pdf", 2);
        string output = Path.Combine(_tempDir, "extracted_fail_range.pdf");

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _sut.ExtractPagesAsync(input, output, range));
    }

    [Fact]
    public async Task InsertBlankPageAsync_NegativePage_ThrowsArgumentOutOfRangeException()
    {
        string input = CreateSamplePdf("to_insert_fail.pdf", 2);
        string output = Path.Combine(_tempDir, "inserted_fail.pdf");

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _sut.InsertBlankPageAsync(input, output, -1));
    }

    [Fact]
    public async Task DecryptAsync_WrongPassword_ThrowsException()
    {
        string input = CreateSamplePdf("to_encrypt_fail.pdf", 2);
        string encrypted = Path.Combine(_tempDir, "encrypted_fail.pdf");
        await _sut.EncryptAsync(input, encrypted, "CorrectPassword123");

        string decrypted = Path.Combine(_tempDir, "decrypted_fail.pdf");

        await Assert.ThrowsAnyAsync<Exception>(() =>
            _sut.DecryptAsync(encrypted, decrypted, "WrongPassword"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task DecryptAsync_EmptyPassword_ThrowsArgumentException(string pwd)
    {
        string encrypted = CreateSamplePdf("to_decrypt_empty_pwd.pdf", 1);
        string decrypted = Path.Combine(_tempDir, "dec.pdf");

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _sut.DecryptAsync(encrypted, decrypted, pwd));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task SplitPdfAsync_InvalidPagesPerSplit_ThrowsArgumentOutOfRangeException(int splitCount)
    {
        string input = CreateSamplePdf("to_split_invalid.pdf", 3);
        string splitDir = Path.Combine(_tempDir, "split_invalid");

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _sut.SplitPdfAsync(input, splitDir, splitCount));
    }

    [Fact]
    public async Task ConvertPdfToImagesAsync_NonExistentFile_ThrowsFileNotFoundException()
    {
        string missing = Path.Combine(_tempDir, "missing.pdf");
        string outDir = Path.Combine(_tempDir, "missing_images");

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            _sut.ConvertPdfToImagesAsync(missing, outDir, MagickFormat.Png));
    }
}

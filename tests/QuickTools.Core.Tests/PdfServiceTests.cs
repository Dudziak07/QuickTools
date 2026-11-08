using QuickTools.Core.Services;
using Xunit;

namespace QuickTools.Core.Tests;

public class PdfServiceTests
{
    private readonly PdfService _sut = new();

    [Theory]
    [InlineData("1", new[] { 1 })]
    [InlineData("1-3", new[] { 1, 2, 3 })]
    [InlineData("1-3, 5, 8-10", new[] { 1, 2, 3, 5, 8, 9, 10 })]
    [InlineData("5, 2, 8", new[] { 2, 5, 8 })] // Sorted
    [InlineData("1-3, 2-4", new[] { 1, 2, 3, 4 })] // Distinct
    public void ParsePageRange_ValidInputs_ReturnsSortedDistinctPages(string input, int[] expected)
    {
        var result = _sut.ParsePageRange(input);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("5-2", new[] { 2, 3, 4, 5 })] // Inverted range normalized
    [InlineData(" 1 - 3 ,  5 ", new[] { 1, 2, 3, 5 })] // Extra whitespace
    [InlineData("1, 2, , 3,", new[] { 1, 2, 3 })] // Trailing and empty commas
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
    public async Task ExtractPagesAsync_WithEmptyPageRange_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.ExtractPagesAsync("in.pdf", "out.pdf", ""));
    }

    [Fact]
    public async Task InsertBlankPageAsync_WithNegativePage_ThrowsArgumentOutOfRangeException()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _sut.InsertBlankPageAsync("in.pdf", "out.pdf", -1));
    }
}


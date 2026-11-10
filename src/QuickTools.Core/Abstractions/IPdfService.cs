using ImageMagick;
using QuickTools.Core.Models;

namespace QuickTools.Core.Abstractions;

/// <summary>
/// High-performance PDF document manipulation and optimization service.
/// </summary>
public interface IPdfService
{
    /// <summary>
    /// Merges multiple PDF files into a single destination file.
    /// </summary>
    Task MergeAsync(IReadOnlyList<string> sourceFiles, string destinationPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Extracts a specified set or range of pages (e.g. "1-3, 5, 8-10") from the source document.
    /// </summary>
    Task ExtractPagesAsync(string sourceFile, string destinationPath, string pageRange, CancellationToken cancellationToken = default);

    /// <summary>
    /// Splits a PDF document into multiple documents of the specified page size (default: 1 page per file).
    /// </summary>
    Task<IReadOnlyList<string>> SplitPdfAsync(string sourceFile, string destinationDir, int pagesPerSplit = 1, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts a blank page after the specified page number (0 inserts at the beginning).
    /// </summary>
    Task InsertBlankPageAsync(string sourceFile, string destinationPath, int afterPage, CancellationToken cancellationToken = default);

    /// <summary>
    /// Secures a PDF file with password protection.
    /// </summary>
    Task EncryptAsync(string sourceFile, string destinationPath, string password, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes password encryption from an encrypted PDF document using the current password.
    /// </summary>
    Task DecryptAsync(string sourceFile, string destinationPath, string password, CancellationToken cancellationToken = default);

    /// <summary>
    /// Converts a sequence of image files into a single multi-page PDF document.
    /// </summary>
    Task ConvertImagesToPdfAsync(IReadOnlyList<string> imagePaths, string destinationPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Exports/renders pages of a PDF document into image files.
    /// </summary>
    Task<IReadOnlyList<string>> ConvertPdfToImagesAsync(string sourceFile, string destinationDir, MagickFormat format = MagickFormat.Png, int dpi = 150, CancellationToken cancellationToken = default);

    /// <summary>
    /// Rotates selected pages or all pages of a PDF document by 90, 180, or 270 degrees clockwise.
    /// </summary>
    Task RotatePagesAsync(string sourceFile, string destinationPath, PdfRotationAngle rotation, string pageRange = "all", CancellationToken cancellationToken = default);

    /// <summary>
    /// Compresses content streams, structure, and embedded images within a PDF document.
    /// </summary>
    Task<CompressionResult> CompressPdfAsync(string sourceFile, string destinationPath, CompressionOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    /// Parses a human-readable page range string like "1-3, 5, 8-10" into a distinct sorted list of 1-based page indices.
    /// </summary>
    IReadOnlyList<int> ParsePageRange(string pageRange);
}


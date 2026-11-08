using ImageMagick;
using QuickTools.Core.Models;

namespace QuickTools.Core.Abstractions;

/// <summary>
/// Parallel image format conversion and optimization service.
/// </summary>
public interface IImageService
{
    /// <summary>
    /// Gets the set of supported input image file extensions (including leading dot).
    /// </summary>
    IReadOnlySet<string> SupportedExtensions { get; }

    /// <summary>
    /// Converts a batch of image files to the target format in parallel.
    /// </summary>
    Task ConvertBatchAsync(
        IReadOnlyList<string> sourceFiles,
        string destinationDir,
        MagickFormat targetFormat,
        Func<string, Task>? onFileStart = null,
        Action<string, int>? onFileProgress = null,
        Func<string, Task>? onFileComplete = null,
        Action<string, Exception>? onFileError = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Compresses a single image file with size safety check.
    /// </summary>
    Task<CompressionResult> CompressImageAsync(
        string sourcePath,
        string destinationPath,
        CompressionOptions options,
        CancellationToken cancellationToken = default);
}


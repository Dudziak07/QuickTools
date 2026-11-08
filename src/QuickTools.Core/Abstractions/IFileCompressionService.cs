using QuickTools.Core.Models;

namespace QuickTools.Core.Abstractions;

/// <summary>
/// Unified compression and minification service for multiple file formats (PDF, Images, Office, SVG, Code).
/// </summary>
public interface IFileCompressionService
{
    /// <summary>
    /// Checks whether the specified file extension is supported for compression.
    /// </summary>
    bool CanCompress(string filePath);

    /// <summary>
    /// Compresses a file using the optimal format-specific engine.
    /// Guarantees that the resulting file will never exceed the original file size.
    /// </summary>
    Task<CompressionResult> CompressAsync(
        string sourcePath,
        string destinationPath,
        CompressionOptions options,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}


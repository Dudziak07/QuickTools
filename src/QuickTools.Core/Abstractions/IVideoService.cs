using QuickTools.Core.Models;

namespace QuickTools.Core.Abstractions;

/// <summary>
/// Video compression service powered by FFmpeg.
/// </summary>
public interface IVideoService
{
    /// <summary>
    /// Checks whether FFmpeg executable is currently available on the system.
    /// </summary>
    bool IsAvailable();

    /// <summary>
    /// Gets the resolved path to the FFmpeg executable, if found.
    /// </summary>
    string? GetExecutablePath();

    /// <summary>
    /// Compresses an MP4 video file using H.264 / AAC encoding.
    /// </summary>
    Task<CompressionResult> CompressVideoAsync(
        string sourcePath,
        string destinationPath,
        CompressionOptions options,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}


using QuickTools.Core.Models;

namespace QuickTools.Core.Abstractions;

/// <summary>
/// Video compression service powered by FFmpeg.
/// </summary>
public interface IVideoService
{
    /// <summary>
    /// Gets the set of supported video container extensions (case-insensitive).
    /// </summary>
    IReadOnlySet<string> SupportedExtensions { get; }

    /// <summary>
    /// Checks whether FFmpeg executable is currently available on the system.
    /// </summary>
    bool IsAvailable();

    /// <summary>
    /// Gets the resolved path to the FFmpeg executable, if found.
    /// </summary>
    string? GetExecutablePath();

    /// <summary>
    /// Detects the best working FFmpeg video encoder for the given codec and hardware acceleration preference.
    /// Falls back to CPU (<c>libx264</c> / <c>libx265</c>) when no working GPU encoder is available.
    /// </summary>
    string DetectHardwareEncoder(
        VideoCodec codec = VideoCodec.H264,
        VideoHardwareAcceleration preference = VideoHardwareAcceleration.Auto);

    /// <summary>
    /// Compresses a video file using H.264 / H.265 and AAC encoding with optional GPU acceleration.
    /// </summary>
    Task<CompressionResult> CompressVideoAsync(
        string sourcePath,
        string destinationPath,
        CompressionOptions options,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}

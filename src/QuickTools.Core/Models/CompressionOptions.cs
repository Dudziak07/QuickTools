namespace QuickTools.Core.Models;

/// <summary>
/// Hardware acceleration backend used when encoding video via FFmpeg.
/// </summary>
public enum VideoHardwareAcceleration
{
    Auto,
    CpuOnly,
    Nvenc,
    Amf,
    Qsv,
    Vaapi
}

/// <summary>
/// Output video codec used when compressing video files via FFmpeg.
/// </summary>
public enum VideoCodec
{
    H264,
    H265
}

/// <summary>
/// Options controlling file compression and metadata stripping behavior.
/// </summary>
public record CompressionOptions
{
    /// <summary>
    /// Compression intensity from 1 (lossless / highest visual quality) to 100 (maximum compression).
    /// </summary>
    public int CompressionRatio { get; init; } = 1;

    /// <summary>
    /// When true, removes unnecessary metadata (EXIF, comments, document properties, author names).
    /// </summary>
    public bool StripMetadata { get; init; } = true;

    /// <summary>
    /// Hardware acceleration preference for FFmpeg video encoding.
    /// Defaults to <see cref="VideoHardwareAcceleration.Auto"/> with automatic CPU fallback.
    /// </summary>
    public VideoHardwareAcceleration HardwareAcceleration { get; init; } = VideoHardwareAcceleration.Auto;

    /// <summary>
    /// Target video codec for FFmpeg encoding.
    /// </summary>
    public VideoCodec VideoCodec { get; init; } = VideoCodec.H264;
}

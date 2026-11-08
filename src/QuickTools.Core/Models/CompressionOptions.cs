namespace QuickTools.Core.Models;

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
}


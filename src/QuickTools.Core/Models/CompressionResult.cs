namespace QuickTools.Core.Models;

/// <summary>
/// Represents the result of a file compression or optimization operation.
/// </summary>
public record CompressionResult
{
    public required string SourcePath { get; init; }
    public required string DestinationPath { get; init; }
    public long OriginalSizeBytes { get; init; }
    public long CompressedSizeBytes { get; init; }
    public bool IsSuccess { get; init; } = true;
    public string? ErrorMessage { get; init; }

    public long SavedBytes => Math.Max(0, OriginalSizeBytes - CompressedSizeBytes);
    public double SavedPercentage => OriginalSizeBytes > 0 ? (double)SavedBytes / OriginalSizeBytes * 100.0 : 0.0;
    public bool IsSmaller => CompressedSizeBytes < OriginalSizeBytes;

    public static CompressionResult Failure(string sourcePath, string destPath, string errorMessage) => new()
    {
        SourcePath = sourcePath,
        DestinationPath = destPath,
        IsSuccess = false,
        ErrorMessage = errorMessage
    };
}


using System.Collections.Frozen;
using ImageMagick;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Common;
using QuickTools.Core.Models;

namespace QuickTools.Core.Services;

/// <summary>
/// High-performance implementation of <see cref="IImageService"/> using ImageMagick and Parallel.ForEachAsync.
/// </summary>
public class ImageService : IImageService
{
    private readonly ILogger<ImageService> _logger;
    private readonly int _maxDegreeOfParallelism;

    private static readonly FrozenSet<string> Extensions = new[]
    {
        ".jpg", ".jpeg", ".png", ".webp", ".heic", ".bmp", ".tiff", ".tif", ".gif", ".ico", ".tga"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public IReadOnlySet<string> SupportedExtensions => Extensions;

    public ImageService(ILogger<ImageService>? logger = null, int? maxDegreeOfParallelism = null)
    {
        _logger = logger ?? NullLogger<ImageService>.Instance;
        _maxDegreeOfParallelism = maxDegreeOfParallelism ?? Math.Max(1, Environment.ProcessorCount);
    }

    /// <inheritdoc />
    public async Task ConvertBatchAsync(
        IReadOnlyList<string> sourceFiles,
        string destinationDir,
        MagickFormat targetFormat,
        Func<string, Task>? onFileStart = null,
        Action<string, int>? onFileProgress = null,
        Func<string, Task>? onFileComplete = null,
        Action<string, Exception>? onFileError = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceFiles);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationDir);

        if (sourceFiles.Count == 0)
        {
            throw new ArgumentException("Source files collection cannot be empty.", nameof(sourceFiles));
        }

        if (!Directory.Exists(destinationDir))
        {
            Directory.CreateDirectory(destinationDir);
        }

        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = _maxDegreeOfParallelism,
            CancellationToken = cancellationToken
        };

        string targetExtension = GetExtensionForFormat(targetFormat);
        HashSet<string> usedPaths = [with(sourceFiles.Count, StringComparer.OrdinalIgnoreCase)];
        var pathLock = new Lock();

        // Prevent OpenMP thread oversubscription during large multi-file batches
        bool limitOpenMp = sourceFiles.Count > 1;
        ulong previousThreadLimit = ResourceLimits.Thread;
        if (limitOpenMp)
        {
            ResourceLimits.Thread = 1;
        }

        try
        {
            await Parallel.ForEachAsync(sourceFiles, options, async (filePath, ct) =>
            {
                try
                {
                    if (onFileStart != null)
                    {
                        await onFileStart(filePath);
                    }

                    using (var image = new MagickImage())
                    {
                        await image.ReadAsync(filePath, ct);

                        if (onFileProgress != null)
                        {
                            image.Progress += (_, e) =>
                            {
                                onFileProgress(filePath, (int)e.Progress);
                            };
                        }

                        string fileName = Path.GetFileNameWithoutExtension(filePath);
                        string destPath;
                        lock (pathLock)
                        {
                            destPath = Path.Combine(destinationDir, $"{fileName}.{targetExtension}");
                            int suffix = 1;
                            while (!usedPaths.Add(destPath))
                            {
                                destPath = Path.Combine(destinationDir, $"{fileName}_{suffix++}.{targetExtension}");
                            }
                        }

                        await image.WriteAsync(destPath, targetFormat, ct);
                    }

                    if (onFileComplete != null)
                    {
                        await onFileComplete(filePath);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to convert file {FilePath}", filePath);
                    onFileError?.Invoke(filePath, ex);
                }
            });
        }
        finally
        {
            if (limitOpenMp)
            {
                ResourceLimits.Thread = previousThreadLimit;
            }
        }
    }

    /// <inheritdoc />
    public async Task<CompressionResult> CompressImageAsync(
        string sourcePath,
        string destinationPath,
        CompressionOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        ArgumentNullException.ThrowIfNull(options);

        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("Source image file not found.", sourcePath);
        }

        long originalSize = new FileInfo(sourcePath).Length;
        string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        string tempFile = TempFileManager.CreateTempFilePath(ext);

        try
        {
            bool isMultiFrame = ext is ".gif" or ".tiff" or ".tif" or ".ico";

            if (isMultiFrame)
            {
                using var collection = new MagickImageCollection();
                await collection.ReadAsync(sourcePath, cancellationToken);

                foreach (var frame in collection)
                {
                    if (options.StripMetadata)
                    {
                        frame.Strip();
                    }

                    if (frame.Format is MagickFormat.Tiff or MagickFormat.Tif)
                    {
                        frame.Settings.Compression = CompressionMethod.Zip;
                    }
                }

                if (ext == ".gif")
                {
                    collection.Optimize();
                }

                await collection.WriteAsync(tempFile, cancellationToken);
            }
            else
            {
                using var image = new MagickImage();
                await image.ReadAsync(sourcePath, cancellationToken);

                if (options.StripMetadata)
                {
                    image.Strip();
                }

                ApplyImageOptimization(image, options.CompressionRatio);

                await image.WriteAsync(tempFile, image.Format, cancellationToken);
            }

            long compressedSize = new FileInfo(tempFile).Length;
            string destDir = Path.GetDirectoryName(destinationPath) ?? string.Empty;
            if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
            {
                Directory.CreateDirectory(destDir);
            }

            if (compressedSize < originalSize)
            {
                if (File.Exists(destinationPath))
                {
                    File.Delete(destinationPath);
                }
                File.Move(tempFile, destinationPath);
                return new CompressionResult
                {
                    SourcePath = sourcePath,
                    DestinationPath = destinationPath,
                    OriginalSizeBytes = originalSize,
                    CompressedSizeBytes = compressedSize
                };
            }
            else
            {
                if (File.Exists(destinationPath))
                {
                    File.Delete(destinationPath);
                }
                File.Copy(sourcePath, destinationPath);
                return new CompressionResult
                {
                    SourcePath = sourcePath,
                    DestinationPath = destinationPath,
                    OriginalSizeBytes = originalSize,
                    CompressedSizeBytes = originalSize
                };
            }
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                try { File.Delete(tempFile); } catch { }
            }
        }
    }

    private static void ApplyImageOptimization(MagickImage image, int compressionRatio)
    {
        var format = image.Format;
        if (format == MagickFormat.Png)
        {
            image.Settings.SetDefine(MagickFormat.Png, "compression-level", "9");
            image.Settings.SetDefine(MagickFormat.Png, "compression-filter", "5");
            image.Settings.SetDefine(MagickFormat.Png, "compression-strategy", "1");

            if (compressionRatio > 1)
            {
                int colors = (int)Math.Clamp(256 - (compressionRatio - 1) * 2.4, 16, 256);
                image.Quantize(new QuantizeSettings
                {
                    Colors = (uint)colors,
                    DitherMethod = DitherMethod.FloydSteinberg
                });
            }
        }
        else if (format is MagickFormat.Jpeg or MagickFormat.Jpg)
        {
            image.Settings.Interlace = Interlace.Plane;
            image.Settings.SetDefine(MagickFormat.Jpeg, "optimize-coding", "true");
            image.Quality = (uint)Math.Clamp(101 - compressionRatio, 1, 100);
        }
        else if (format == MagickFormat.WebP)
        {
            image.Settings.SetDefine(MagickFormat.WebP, "method", "6");
            if (compressionRatio == 1)
            {
                image.Settings.SetDefine(MagickFormat.WebP, "lossless", "true");
            }
            else
            {
                image.Settings.SetDefine(MagickFormat.WebP, "lossless", "false");
                image.Quality = (uint)Math.Clamp(101 - compressionRatio, 1, 100);
            }
        }
    }

    private static string GetExtensionForFormat(MagickFormat format) => format switch
    {
        MagickFormat.Jpg or MagickFormat.Jpeg => "jpg",
        MagickFormat.Png => "png",
        MagickFormat.WebP => "webp",
        MagickFormat.Heic => "heic",
        MagickFormat.Bmp => "bmp",
        MagickFormat.Gif => "gif",
        MagickFormat.Ico => "ico",
        MagickFormat.Pdf => "pdf",
        MagickFormat.Tiff or MagickFormat.Tif => "tiff",
        _ => format.ToString().ToLowerInvariant()
    };
}


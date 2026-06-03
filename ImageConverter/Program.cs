using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ImageMagick;

namespace ImageConverter;

internal class Program
{
    public static async Task Main(string[] args)
    {
        Console.WriteLine("ImageConverter Engine Initialized.");
        await Task.CompletedTask;
    }
}

/// <summary>
/// A high-performance, multi-threaded image conversion engine.
/// </summary>
/// <param name="maxDegreeOfParallelism">The maximum number of concurrent file tasks.</param>
internal class ConversionEngine(int maxDegreeOfParallelism)
{
    private readonly int _maxDegreeOfParallelism = maxDegreeOfParallelism;

    /// <summary>
    /// Converts a batch of images to the target format in parallel.
    /// </summary>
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
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = _maxDegreeOfParallelism,
            CancellationToken = cancellationToken
        };

        if (!Directory.Exists(destinationDir))
        {
            Directory.CreateDirectory(destinationDir);
        }

        await Parallel.ForEachAsync(sourceFiles, options, async (filePath, ct) =>
        {
            try
            {
                if (onFileStart is not null)
                {
                    await onFileStart(filePath);
                }

                using (var image = new MagickImage())
                {
                    // Read image asynchronously
                    await image.ReadAsync(filePath, ct);

                    // Subscribe to native progress callback
                    if (onFileProgress is not null)
                    {
                        image.Progress += (sender, e) =>
                        {
                            onFileProgress(filePath, (int)e.Progress);
                        };
                    }

                    string fileName = Path.GetFileNameWithoutExtension(filePath);
                    string extension = GetExtensionForFormat(targetFormat);
                    string destPath = Path.Combine(destinationDir, $"{fileName}.{extension}");

                    // Write output image asynchronously
                    await image.WriteAsync(destPath, targetFormat, ct);
                }

                if (onFileComplete is not null)
                {
                    await onFileComplete(filePath);
                }
            }
            catch (Exception ex)
            {
                onFileError?.Invoke(filePath, ex);
            }
        });
    }

    /// <summary>
    /// Gets the standard file extension for a given MagickFormat.
    /// </summary>
    private static string GetExtensionForFormat(MagickFormat format)
    {
        return format switch
        {
            MagickFormat.Jpg or MagickFormat.Jpeg => "jpg",
            MagickFormat.Png => "png",
            MagickFormat.WebP => "webp",
            MagickFormat.Heic => "heic",
            MagickFormat.Bmp => "bmp",
            MagickFormat.Tiff or MagickFormat.Tif => "tiff",
            _ => format.ToString().ToLowerInvariant()
        };
    }
}

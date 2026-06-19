using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ImageMagick;

namespace ImageConverter;

/// <summary>
/// A high-performance engine for compressing image files losslessly by stripping metadata and optimizing encoding.
/// </summary>
internal static class ImageCompressorEngine
{
    /// <summary>
    /// Compresses a single image file and saves it to the destination.
    /// If the compressed size is larger, it falls back to copying the original file.
    /// </summary>
    public static async Task CompressImageAsync(string sourcePath, string destinationPath, bool stripMetadata, int compressionRatio, CancellationToken ct = default)
    {
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("Source file not found.", sourcePath);
        }

        string destDir = Path.GetDirectoryName(destinationPath) ?? string.Empty;
        if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
        {
            Directory.CreateDirectory(destDir);
        }

        // 1. Get original size
        long originalSize = new FileInfo(sourcePath).Length;

        // 2. Perform compression in a temporary file to compare sizes first
        string tempFile = Path.Combine(Path.GetTempPath(), $"quicktools_comp_{Guid.NewGuid()}.tmp");

        try
        {
            string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            bool isMultiFrame = ext == ".gif" || ext == ".tiff" || ext == ".tif" || ext == ".ico";

            if (isMultiFrame)
            {
                using (var collection = new MagickImageCollection())
                {
                    await collection.ReadAsync(sourcePath, ct);

                    foreach (var image in collection)
                    {
                        if (stripMetadata)
                        {
                            image.Strip();
                        }

                        if (image.Format == MagickFormat.Tiff || image.Format == MagickFormat.Tif)
                        {
                            image.Settings.Compression = CompressionMethod.Zip;
                        }
                    }

                    if (ext == ".gif")
                    {
                        collection.Optimize(); // Lossless frame optimization
                    }

                    await collection.WriteAsync(tempFile, ct);
                }
            }
            else
            {
                using (var image = new MagickImage())
                {
                    await image.ReadAsync(sourcePath, ct);

                    // Strip EXIF, IPTC profiles, comments, etc.
                    if (stripMetadata)
                    {
                        image.Strip();
                    }

                    // Format-specific optimizations
                    var format = image.Format;
                    if (format == MagickFormat.Png)
                    {
                        image.Settings.SetDefine(MagickFormat.Png, "compression-level", "9");
                        image.Settings.SetDefine(MagickFormat.Png, "compression-filter", "5");
                        image.Settings.SetDefine(MagickFormat.Png, "compression-strategy", "1");

                        if (compressionRatio > 1)
                        {
                            // Lossy PNG compression (quantization)
                            int colors = (int)Math.Clamp(256 - (compressionRatio - 1) * 2.4, 16, 256);
                            image.Quantize(new QuantizeSettings
                            {
                                Colors = (uint)colors,
                                DitherMethod = DitherMethod.FloydSteinberg
                            });
                        }
                    }
                    else if (format == MagickFormat.Jpeg || format == MagickFormat.Jpg)
                    {
                        // Enable progressive JPEG (often smaller, loads progressively)
                        image.Settings.Interlace = Interlace.Plane;
                        // Optimize Huffman coding tables
                        image.Settings.SetDefine(MagickFormat.Jpeg, "optimize-coding", "true");
                        
                        // Map compression ratio to quality (101 - ratio)
                        image.Quality = (uint)Math.Clamp(101 - compressionRatio, 1, 100);
                    }
                    else if (format == MagickFormat.WebP)
                    {
                        image.Settings.SetDefine(MagickFormat.WebP, "method", "6"); // highest effort (0-6)
                        if (compressionRatio == 1)
                        {
                            // Enable native lossless WebP compression
                            image.Settings.SetDefine(MagickFormat.WebP, "lossless", "true");
                        }
                        else
                        {
                            // Lossy WebP with quality
                            image.Settings.SetDefine(MagickFormat.WebP, "lossless", "false");
                            image.Quality = (uint)Math.Clamp(101 - compressionRatio, 1, 100);
                        }
                    }

                    // Write to temp file
                    await image.WriteAsync(tempFile, ct);
                }
            }

            // 3. Compare sizes
            long compressedSize = new FileInfo(tempFile).Length;

            if (compressedSize < originalSize)
            {
                // Compressed is smaller, copy it to target
                if (File.Exists(destinationPath))
                {
                    File.Delete(destinationPath);
                }
                File.Move(tempFile, destinationPath);
            }
            else
            {
                // Compressed is larger or equal, copy original file instead
                if (File.Exists(destinationPath))
                {
                    File.Delete(destinationPath);
                }
                File.Copy(sourcePath, destinationPath);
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
}

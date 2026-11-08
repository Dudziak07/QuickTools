using ImageMagick;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using PdfSharp.Pdf.Security;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Models;

namespace QuickTools.Core.Services;

/// <summary>
/// High-performance implementation of <see cref="IPdfService"/> using PDFsharp and ImageMagick.
/// </summary>
public class PdfService : IPdfService
{
    private readonly ILogger<PdfService> _logger;

    public PdfService(ILogger<PdfService>? logger = null)
    {
        _logger = logger ?? NullLogger<PdfService>.Instance;
    }

    /// <inheritdoc />
    public Task MergeAsync(IReadOnlyList<string> sourceFiles, string destinationPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceFiles);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        if (sourceFiles.Count < 2)
        {
            throw new ArgumentException("At least two PDF files are required for merging.", nameof(sourceFiles));
        }

        return Task.Run(() =>
        {
            using var outputDocument = new PdfDocument();
            foreach (var file in sourceFiles)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var inputDocument = PdfReader.Open(file, PdfDocumentOpenMode.Import);
                int count = inputDocument.PageCount;
                for (int idx = 0; idx < count; idx++)
                {
                    outputDocument.AddPage(inputDocument.Pages[idx]);
                }
            }
            outputDocument.Save(destinationPath);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task ExtractPagesAsync(string sourceFile, string destinationPath, string pageRange, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        var pagesToKeep = ParsePageRange(pageRange);
        if (pagesToKeep.Count == 0)
        {
            throw new ArgumentException("No valid pages specified in the page range input.", nameof(pageRange));
        }

        return Task.Run(() =>
        {
            using var inputDocument = PdfReader.Open(sourceFile, PdfDocumentOpenMode.Import);
            using var outputDocument = new PdfDocument();

            int totalPages = inputDocument.PageCount;
            foreach (int pageNum in pagesToKeep)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (pageNum >= 1 && pageNum <= totalPages)
                {
                    outputDocument.AddPage(inputDocument.Pages[pageNum - 1]);
                }
            }

            outputDocument.Save(destinationPath);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task InsertBlankPageAsync(string sourceFile, string destinationPath, int afterPage, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        if (afterPage < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(afterPage), "Page number must be 0 or greater.");
        }

        return Task.Run(() =>
        {
            using var inputDocument = PdfReader.Open(sourceFile, PdfDocumentOpenMode.Import);
            using var outputDocument = new PdfDocument();

            int totalPages = inputDocument.PageCount;
            if (afterPage == 0)
            {
                outputDocument.AddPage();
            }

            for (int idx = 0; idx < totalPages; idx++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                outputDocument.AddPage(inputDocument.Pages[idx]);
                if (idx + 1 == afterPage)
                {
                    outputDocument.AddPage();
                }
            }

            if (afterPage > totalPages)
            {
                outputDocument.AddPage();
            }

            outputDocument.Save(destinationPath);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task EncryptAsync(string sourceFile, string destinationPath, string password, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        return Task.Run(() =>
        {
            using var inputDocument = PdfReader.Open(sourceFile, PdfDocumentOpenMode.Import);
            using var outputDocument = new PdfDocument();

            int totalPages = inputDocument.PageCount;
            for (int idx = 0; idx < totalPages; idx++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                outputDocument.AddPage(inputDocument.Pages[idx]);
            }

            PdfSecuritySettings securitySettings = outputDocument.SecuritySettings;
            securitySettings.UserPassword = password;
            securitySettings.PermitPrint = true;
            securitySettings.PermitModifyDocument = false;
            securitySettings.PermitExtractContent = false;

            outputDocument.Save(destinationPath);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task ConvertImagesToPdfAsync(IReadOnlyList<string> imagePaths, string destinationPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(imagePaths);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        return Task.Run(() =>
        {
            using var outputDocument = new PdfDocument();
            foreach (var imgPath in imagePaths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!File.Exists(imgPath)) continue;

                var page = outputDocument.AddPage();
                using var image = XImage.FromFile(imgPath);
                double width = image.PointWidth;
                double height = image.PointHeight;
                page.Width = XUnit.FromPoint(width);
                page.Height = XUnit.FromPoint(height);

                using var gfx = XGraphics.FromPdfPage(page);
                gfx.DrawImage(image, 0, 0, width, height);
            }
            outputDocument.Save(destinationPath);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task RotatePagesAsync(string sourceFile, string destinationPath, PdfRotationAngle rotation, string pageRange = "all", CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        int angle = (int)rotation;

        return Task.Run(() =>
        {
            using var inputDocument = PdfReader.Open(sourceFile, PdfDocumentOpenMode.Import);
            using var outputDocument = new PdfDocument();

            int totalPages = inputDocument.PageCount;
            HashSet<int>? pagesToRotate = null;

            if (!string.IsNullOrWhiteSpace(pageRange) &&
                !pageRange.Equals("all", StringComparison.OrdinalIgnoreCase) &&
                !pageRange.Equals("wszystkie", StringComparison.OrdinalIgnoreCase))
            {
                pagesToRotate = new HashSet<int>(ParsePageRange(pageRange));
            }

            for (int idx = 0; idx < totalPages; idx++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var page = outputDocument.AddPage(inputDocument.Pages[idx]);
                int pageNum = idx + 1;
                if (pagesToRotate == null || pagesToRotate.Contains(pageNum))
                {
                    page.Rotate = (page.Rotate + angle) % 360;
                }
            }

            outputDocument.Save(destinationPath);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CompressionResult> CompressPdfAsync(string sourceFile, string destinationPath, CompressionOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        ArgumentNullException.ThrowIfNull(options);

        if (!File.Exists(sourceFile))
        {
            throw new FileNotFoundException("Source PDF document not found.", sourceFile);
        }

        long originalSize = new FileInfo(sourceFile).Length;
        string tempFile = Path.Combine(Path.GetTempPath(), $"quicktools_pdf_{Guid.NewGuid():N}.tmp");

        try
        {
            await Task.Run(() =>
            {
                using var inputDocument = PdfReader.Open(sourceFile, PdfDocumentOpenMode.Import);
                using var outputDocument = new PdfDocument();

                outputDocument.Options.CompressContentStreams = true;
                outputDocument.Options.NoCompression = false;

                int totalPages = inputDocument.PageCount;
                for (int idx = 0; idx < totalPages; idx++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    outputDocument.AddPage(inputDocument.Pages[idx]);
                }

                if (options.StripMetadata)
                {
                    StripPdfMetadata(outputDocument);
                }

                OptimizePdfEmbeddedImages(outputDocument, options.CompressionRatio, cancellationToken);

                outputDocument.Save(tempFile);
            }, cancellationToken);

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
                    SourcePath = sourceFile,
                    DestinationPath = destinationPath,
                    OriginalSizeBytes = originalSize,
                    CompressedSizeBytes = compressedSize
                };
            }
            else
            {
                // Result was not smaller, preserve original
                if (File.Exists(destinationPath))
                {
                    File.Delete(destinationPath);
                }
                File.Copy(sourceFile, destinationPath);
                return new CompressionResult
                {
                    SourcePath = sourceFile,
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

    /// <inheritdoc />
    public IReadOnlyList<int> ParsePageRange(string pageRange)
    {
        if (string.IsNullOrWhiteSpace(pageRange))
        {
            return Array.Empty<int>();
        }

        var pages = new SortedSet<int>();
        var parts = pageRange.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var part in parts)
        {
            if (part.Contains('-'))
            {
                var rangeParts = part.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (rangeParts.Length == 2 &&
                    int.TryParse(rangeParts[0], out int start) &&
                    int.TryParse(rangeParts[1], out int end) &&
                    start > 0 && end > 0)
                {
                    int min = Math.Min(start, end);
                    int max = Math.Max(start, end);
                    for (int i = min; i <= max; i++)
                    {
                        pages.Add(i);
                    }
                }
            }
            else if (int.TryParse(part, out int val) && val > 0)
            {
                pages.Add(val);
            }
        }

        return pages.ToList();
    }

    private static void StripPdfMetadata(PdfDocument document)
    {
        try { document.Info.Title = string.Empty; } catch { }
        try { document.Info.Author = string.Empty; } catch { }
        try { document.Info.Subject = string.Empty; } catch { }
        try { document.Info.Keywords = string.Empty; } catch { }
        try { document.Info.Creator = string.Empty; } catch { }
        try { document.Info.Elements.Remove("/Producer"); } catch { }
        try { document.Info.Elements.Remove("/CreationDate"); } catch { }
        try { document.Info.Elements.Remove("/ModDate"); } catch { }
    }

    private void OptimizePdfEmbeddedImages(PdfDocument document, int compressionRatio, CancellationToken ct)
    {
        int quality = Math.Clamp(101 - compressionRatio, 30, 95);
        int maxDim = compressionRatio switch
        {
            <= 10 => 3000,
            <= 30 => 2000,
            <= 60 => 1500,
            <= 85 => 1000,
            _ => 800
        };

        try
        {
            var objects = document.Internals.GetAllObjects();
            foreach (var obj in objects)
            {
                ct.ThrowIfCancellationRequested();
                if (obj is not PdfDictionary dict) continue;

                var subtype = dict.Elements.GetName("/Subtype");
                if (subtype != "/Image") continue;

                if (dict.Elements.GetBoolean("/ImageMask") || dict.Stream == null)
                {
                    continue;
                }

                byte[] rawBytes = dict.Stream.Value;
                if (rawBytes.Length == 0) continue;

                var filter = dict.Elements.GetName("/Filter");

                if (filter == "/DCTDecode")
                {
                    ProcessJpegStream(dict, rawBytes, maxDim, quality);
                }
                else if (filter == "/FlateDecode")
                {
                    ProcessFlateStream(dict, rawBytes, maxDim, quality);
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Non-fatal warning during PDF embedded image optimization");
        }
    }

    private static void ProcessJpegStream(PdfDictionary dict, byte[] rawBytes, int maxDim, int quality)
    {
        try
        {
            using var image = new MagickImage(rawBytes);
            bool modified = false;

            if (image.Width > maxDim || image.Height > maxDim)
            {
                image.Resize(new MagickGeometry((uint)maxDim, (uint)maxDim) { Greater = true });
                modified = true;
            }

            image.Quality = (uint)quality;
            byte[] compressed = image.ToByteArray(MagickFormat.Jpeg);

            if (compressed.Length < rawBytes.Length || modified)
            {
                dict.Stream.Value = compressed;
                dict.Elements.SetInteger("/Length", compressed.Length);
            }
        }
        catch
        {
            // Keep original stream unmodified
        }
    }

    private static void ProcessFlateStream(PdfDictionary dict, byte[] rawBytes, int maxDim, int quality)
    {
        try
        {
            int predictor = 1;
            int bpcParam = 8;
            int colorsParam = 1;

            var decodeParmsItem = Dereference(dict.Elements["/DecodeParms"]);
            if (decodeParmsItem is PdfDictionary d)
            {
                if (d.Elements.ContainsKey("/Predictor")) predictor = d.Elements.GetInteger("/Predictor");
                if (d.Elements.ContainsKey("/BitsPerComponent")) bpcParam = d.Elements.GetInteger("/BitsPerComponent");
                if (d.Elements.ContainsKey("/Colors")) colorsParam = d.Elements.GetInteger("/Colors");
            }

            if (dict.Elements.ContainsKey("/BitsPerComponent") && dict.Elements["/BitsPerComponent"] is PdfInteger pi)
            {
                bpcParam = pi.Value;
            }

            var csObj = dict.Elements["/ColorSpace"];
            if (csObj != null)
            {
                colorsParam = GetColorSpaceComponents(csObj);
                if (IsIndexedColorSpace(csObj)) return;
            }
            else
            {
                return;
            }

            if (bpcParam != 8) return;

            string mapping = colorsParam switch
            {
                3 => "RGB",
                1 => "I",
                4 => "CMYK",
                _ => string.Empty
            };

            if (string.IsNullOrEmpty(mapping)) return;

            dict.Stream.TryUncompress();
            byte[] predictedBytes = dict.Stream.Value;
            if (predictedBytes == null || predictedBytes.Length == 0) return;

            int width = dict.Elements.GetInteger("/Width");
            int height = dict.Elements.GetInteger("/Height");
            if (width <= 0 || height <= 0) return;

            byte[] decodedBytes = predictor switch
            {
                2 => DecodeTiffPredictor(predictedBytes, width, height, colorsParam, bpcParam),
                >= 10 => DecodePngPredictor(predictedBytes, width, height, colorsParam, bpcParam),
                _ => predictedBytes
            };

            var pixelStorage = new PixelReadSettings((uint)width, (uint)height, StorageType.Char, mapping);
            using var image = new MagickImage(decodedBytes, pixelStorage);
            if (colorsParam == 4)
            {
                image.ColorSpace = ColorSpace.sRGB;
            }

            bool modified = false;
            if (image.Width > maxDim || image.Height > maxDim)
            {
                image.Resize(new MagickGeometry((uint)maxDim, (uint)maxDim) { Greater = true });
                modified = true;
            }

            image.Quality = (uint)quality;
            byte[] compressed = image.ToByteArray(MagickFormat.Jpeg);

            if (compressed.Length < rawBytes.Length || modified)
            {
                dict.Stream.Value = compressed;
                dict.Elements.SetInteger("/Length", compressed.Length);
                dict.Elements.SetName("/Filter", "/DCTDecode");
                dict.Elements.Remove("/DecodeParms");
            }
        }
        catch
        {
            // On failure, preserve rawBytes
            try
            {
                dict.Stream.Value = rawBytes;
                dict.Elements.SetInteger("/Length", rawBytes.Length);
            }
            catch { }
        }
    }

    private static PdfItem? Dereference(PdfItem? item) => item is PdfReference r ? r.Value : item;

    private static bool MatchName(string name, string expected)
    {
        if (string.IsNullOrEmpty(name)) return false;
        return name.StartsWith('/') ?
            name[1..].Equals(expected, StringComparison.OrdinalIgnoreCase) :
            name.Equals(expected, StringComparison.OrdinalIgnoreCase);
    }

    private static int GetColorSpaceComponents(PdfItem? colorSpaceItem)
    {
        colorSpaceItem = Dereference(colorSpaceItem);
        if (colorSpaceItem is PdfName name)
        {
            string cs = name.Value;
            if (MatchName(cs, "DeviceRGB") || MatchName(cs, "RGB") || MatchName(cs, "CalRGB")) return 3;
            if (MatchName(cs, "DeviceGray") || MatchName(cs, "G") || MatchName(cs, "CalGray")) return 1;
            if (MatchName(cs, "DeviceCMYK") || MatchName(cs, "CMYK")) return 4;
            if (MatchName(cs, "Lab")) return 3;
        }
        else if (colorSpaceItem is PdfArray arr && arr.Elements.Count > 0)
        {
            var first = Dereference(arr.Elements[0]);
            if (first is PdfName typeName)
            {
                string val = typeName.Value;
                if (MatchName(val, "Indexed") || MatchName(val, "I")) return 1;
                if (MatchName(val, "ICCBased") && arr.Elements.Count > 1)
                {
                    if (Dereference(arr.Elements[1]) is PdfDictionary iccStream)
                    {
                        int n = iccStream.Elements.GetInteger("/N");
                        if (n > 0) return n;
                    }
                }
                if (MatchName(val, "DeviceRGB") || MatchName(val, "RGB") || MatchName(val, "CalRGB")) return 3;
                if (MatchName(val, "DeviceGray") || MatchName(val, "G") || MatchName(val, "CalGray")) return 1;
                if (MatchName(val, "DeviceCMYK") || MatchName(val, "CMYK")) return 4;
                if (MatchName(val, "Lab")) return 3;
            }
        }
        return 3;
    }

    private static bool IsIndexedColorSpace(PdfItem? colorSpaceItem)
    {
        colorSpaceItem = Dereference(colorSpaceItem);
        if (colorSpaceItem is PdfName name && (MatchName(name.Value, "Indexed") || MatchName(name.Value, "I"))) return true;
        if (colorSpaceItem is PdfArray arr && arr.Elements.Count > 0)
        {
            var first = Dereference(arr.Elements[0]);
            if (first is PdfName typeName && (MatchName(typeName.Value, "Indexed") || MatchName(typeName.Value, "I"))) return true;
        }
        return false;
    }

    private static byte[] DecodePngPredictor(byte[] input, int width, int height, int colors, int bitsPerComponent)
    {
        int bytesPerScanline = (width * colors * bitsPerComponent + 7) / 8;
        int bpp = Math.Max(1, (colors * bitsPerComponent + 7) / 8);

        int scanlineLength = bytesPerScanline + 1;
        byte[] output = new byte[height * bytesPerScanline];
        byte[] priorRow = new byte[bytesPerScanline];
        byte[] currentRow = new byte[bytesPerScanline];

        for (int y = 0; y < height; y++)
        {
            int inputOffset = y * scanlineLength;
            if (inputOffset >= input.Length) break;

            byte filterType = input[inputOffset];
            int dataOffset = inputOffset + 1;

            for (int x = 0; x < bytesPerScanline; x++)
            {
                byte filtered = (dataOffset + x < input.Length) ? input[dataOffset + x] : (byte)0;
                int left = (x >= bpp) ? currentRow[x - bpp] : 0;
                int above = priorRow[x];
                int aboveLeft = (x >= bpp) ? priorRow[x - bpp] : 0;

                int predicted = filterType switch
                {
                    1 => left,
                    2 => above,
                    3 => (left + above) / 2,
                    4 => PaethPredictor(left, above, aboveLeft),
                    _ => 0
                };

                currentRow[x] = (byte)((filtered + predicted) & 0xFF);
            }

            Array.Copy(currentRow, 0, output, y * bytesPerScanline, bytesPerScanline);
            Array.Copy(currentRow, priorRow, bytesPerScanline);
        }

        return output;
    }

    private static int PaethPredictor(int a, int b, int c)
    {
        int p = a + b - c;
        int pa = Math.Abs(p - a);
        int pb = Math.Abs(p - b);
        int pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc) return a;
        if (pb <= pc) return b;
        return c;
    }

    private static byte[] DecodeTiffPredictor(byte[] input, int width, int height, int colors, int bitsPerComponent)
    {
        int bytesPerScanline = (width * colors * bitsPerComponent + 7) / 8;
        int stride = Math.Max(1, (colors * bitsPerComponent + 7) / 8);

        byte[] output = new byte[height * bytesPerScanline];
        for (int y = 0; y < height; y++)
        {
            int offset = y * bytesPerScanline;
            for (int x = 0; x < bytesPerScanline; x++)
            {
                byte encoded = (offset + x < input.Length) ? input[offset + x] : (byte)0;
                int prevValue = (x >= stride) ? output[offset + x - stride] : 0;
                output[offset + x] = (byte)((encoded + prevValue) & 0xFF);
            }
        }
        return output;
    }
}


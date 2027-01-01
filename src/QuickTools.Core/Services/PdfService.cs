using ImageMagick;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using PdfSharp.Pdf.Security;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Common;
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
        string tempFile = TempFileManager.CreateTempFilePath(".tmp");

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

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> SplitPdfAsync(
        string sourceFile,
        string destinationDir,
        int pagesPerSplit = 1,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationDir);

        if (!File.Exists(sourceFile))
        {
            throw new FileNotFoundException("Source PDF file does not exist.", sourceFile);
        }

        if (pagesPerSplit < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(pagesPerSplit), "Pages per split must be at least 1.");
        }

        return Task.Run(() =>
        {
            if (!Directory.Exists(destinationDir))
            {
                Directory.CreateDirectory(destinationDir);
            }

            using var inputDocument = PdfReader.Open(sourceFile, PdfDocumentOpenMode.Import);
            int totalPages = inputDocument.PageCount;
            if (totalPages == 0)
            {
                throw new InvalidOperationException("PDF file contains no pages.");
            }

            var generatedFiles = new List<string>();
            string baseName = Path.GetFileNameWithoutExtension(sourceFile);

            int partIndex = 1;
            for (int i = 0; i < totalPages; i += pagesPerSplit)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var outputDoc = new PdfDocument();
                int end = Math.Min(i + pagesPerSplit, totalPages);
                for (int p = i; p < end; p++)
                {
                    outputDoc.AddPage(inputDocument.Pages[p]);
                }

                string fileName = pagesPerSplit == 1
                    ? $"{baseName}_page_{partIndex:D3}.pdf"
                    : $"{baseName}_part_{partIndex:D3}.pdf";

                string outPath = Path.Combine(destinationDir, fileName);
                outputDoc.Save(outPath);
                generatedFiles.Add(outPath);
                partIndex++;
            }

            return (IReadOnlyList<string>)generatedFiles;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task DecryptAsync(
        string sourceFile,
        string destinationPath,
        string password,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        if (!File.Exists(sourceFile))
        {
            throw new FileNotFoundException("Source PDF file does not exist.", sourceFile);
        }

        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var inputDocument = PdfReader.Open(sourceFile, password, PdfDocumentOpenMode.Import);
            using var outputDocument = new PdfDocument();

            int count = inputDocument.PageCount;
            for (int i = 0; i < count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                outputDocument.AddPage(inputDocument.Pages[i]);
            }

            outputDocument.Save(destinationPath);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> ConvertPdfToImagesAsync(
        string sourceFile,
        string destinationDir,
        MagickFormat format = MagickFormat.Png,
        int dpi = 150,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationDir);

        if (!File.Exists(sourceFile))
        {
            throw new FileNotFoundException("Source PDF file does not exist.", sourceFile);
        }

        return Task.Run(() =>
        {
            if (!Directory.Exists(destinationDir))
            {
                Directory.CreateDirectory(destinationDir);
            }

            string baseName = Path.GetFileNameWithoutExtension(sourceFile);
            string ext = format.ToString().ToLowerInvariant();
            if (ext == "jpeg") ext = "jpg";

            var generatedFiles = new List<string>();

            // Attempt full page vector rasterization via ImageMagick (uses Ghostscript when available)
            bool rasterizedSuccessfully = false;
            try
            {
                var settings = new MagickReadSettings
                {
                    Density = new Density(dpi, dpi)
                };

                using var collection = new MagickImageCollection();
                collection.Read(sourceFile, settings);

                int pageNum = 1;
                foreach (var image in collection)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string outPath = Path.Combine(destinationDir, $"{baseName}_page_{pageNum:D3}.{ext}");
                    image.Write(outPath, format);
                    generatedFiles.Add(outPath);
                    pageNum++;
                }

                if (generatedFiles.Count > 0)
                {
                    rasterizedSuccessfully = true;
                }
            }
            catch (Exception ex) when (ex is MagickDelegateErrorException || ex is MagickMissingDelegateErrorException || ex is MagickException)
            {
                _logger.LogWarning("Ghostscript rasterization failed or unavailable ({Message}). Falling back to embedded image extraction.", ex.Message);
            }

            if (!rasterizedSuccessfully)
            {
                // Fallback: extract embedded images directly from PDF streams via PDFsharp
                using var doc = PdfReader.Open(sourceFile, PdfDocumentOpenMode.Import);
                int imageIndex = 1;

                foreach (var page in doc.Pages)
                {
                    var resources = page.Resources;
                    if (resources == null) continue;

                    var elements = resources.Elements;
                    var xObjects = elements.GetDictionary("/XObject");
                    if (xObjects == null) continue;

                    foreach (var key in xObjects.Elements.Keys)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var item = xObjects.Elements.GetDictionary(key);
                        if (item != null && item.Elements.GetName("/Subtype") == "/Image")
                        {
                            string outPath = Path.Combine(destinationDir, $"{baseName}_img_{imageIndex:D3}.{ext}");
                            if (TryExtractEmbeddedImage(item, format, outPath))
                            {
                                generatedFiles.Add(outPath);
                                imageIndex++;
                            }
                        }
                    }
                }

                if (generatedFiles.Count == 0)
                {
                    throw new InvalidOperationException("No renderable pages (Ghostscript required) or embedded images found in the PDF.");
                }
            }

            return (IReadOnlyList<string>)generatedFiles;
        }, cancellationToken);
    }

    private static bool TryExtractEmbeddedImage(PdfDictionary item, MagickFormat format, string outPath)
    {
        try
        {
            var filter = item.Elements.GetName("/Filter");
            var stream = item.Stream;
            if (stream?.Value == null || stream.Value.Length == 0) return false;

            if (filter == "/DCTDecode")
            {
                byte[] bytes = stream.Value;
                if (format == MagickFormat.Jpg || format == MagickFormat.Jpeg)
                {
                    File.WriteAllBytes(outPath, bytes);
                    return true;
                }
                using var img = new MagickImage(bytes);
                img.Write(outPath, format);
                return true;
            }

            if (filter == "/JPXDecode")
            {
                using var img = new MagickImage(stream.Value);
                img.Write(outPath, format);
                return true;
            }

            item.Stream.TryUncompress();
            byte[] rawBytes = item.Stream.Value;
            if (rawBytes == null || rawBytes.Length == 0) return false;

            int width = item.Elements.GetInteger("/Width");
            int height = item.Elements.GetInteger("/Height");
            if (width <= 0 || height <= 0) return false;

            int bpc = 8;
            if (item.Elements.ContainsKey("/BitsPerComponent") && item.Elements["/BitsPerComponent"] is PdfInteger pi)
            {
                bpc = pi.Value;
            }

            int predictor = 1;
            int colors = 1;
            var decodeParms = Dereference(item.Elements["/DecodeParms"]);
            if (decodeParms is PdfDictionary dp)
            {
                if (dp.Elements.ContainsKey("/Predictor")) predictor = dp.Elements.GetInteger("/Predictor");
                if (dp.Elements.ContainsKey("/BitsPerComponent")) bpc = dp.Elements.GetInteger("/BitsPerComponent");
                if (dp.Elements.ContainsKey("/Colors")) colors = dp.Elements.GetInteger("/Colors");
            }

            var csObj = Dereference(item.Elements["/ColorSpace"]);
            bool isIndexed = IsIndexedColorSpace(csObj);
            if (!isIndexed && csObj != null)
            {
                colors = GetColorSpaceComponents(csObj);
            }

            byte[] decoded = predictor switch
            {
                2 => DecodeTiffPredictor(rawBytes, width, height, colors, bpc),
                >= 10 => DecodePngPredictor(rawBytes, width, height, colors, bpc),
                _ => rawBytes
            };

            if (isIndexed)
            {
                byte[] rgbData = DecodeIndexedPixels(decoded, width, height, bpc, csObj);
                var readSettings = new PixelReadSettings((uint)width, (uint)height, StorageType.Char, "RGB");
                using var img = new MagickImage(rgbData, readSettings);
                img.Write(outPath, format);
                return true;
            }

            if (bpc == 8)
            {
                string mapping = colors switch
                {
                    1 => "I",
                    4 => "CMYK",
                    _ => "RGB"
                };
                var readSettings = new PixelReadSettings((uint)width, (uint)height, StorageType.Char, mapping);
                using var img = new MagickImage(decoded, readSettings);
                if (mapping == "CMYK")
                {
                    img.ColorSpace = ColorSpace.sRGB;
                }
                img.Write(outPath, format);
                return true;
            }

            if (bpc == 1 && colors == 1)
            {
                byte[] grayData = new byte[width * height];
                int stride = (width + 7) / 8;
                for (int y = 0; y < height; y++)
                {
                    int rowStart = y * stride;
                    for (int x = 0; x < width; x++)
                    {
                        int byteIdx = rowStart + (x / 8);
                        if (byteIdx < decoded.Length)
                        {
                            int bit = (decoded[byteIdx] >> (7 - (x % 8))) & 1;
                            grayData[y * width + x] = bit == 1 ? (byte)255 : (byte)0;
                        }
                    }
                }
                var readSettings = new PixelReadSettings((uint)width, (uint)height, StorageType.Char, "I");
                using var img = new MagickImage(grayData, readSettings);
                img.Write(outPath, format);
                return true;
            }

            using (var fallbackImg = new MagickImage(decoded))
            {
                fallbackImg.Write(outPath, format);
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static byte[] DecodeIndexedPixels(byte[] data, int width, int height, int bpc, PdfItem? csObj)
    {
        byte[] palette = Array.Empty<byte>();
        int baseComponents = 3;

        if (csObj is PdfArray arr && arr.Elements.Count >= 4)
        {
            var baseCs = Dereference(arr.Elements[1]);
            if (baseCs is PdfName baseName)
            {
                if (MatchName(baseName.Value, "DeviceGray") || MatchName(baseName.Value, "G"))
                    baseComponents = 1;
                else if (MatchName(baseName.Value, "DeviceCMYK") || MatchName(baseName.Value, "CMYK"))
                    baseComponents = 4;
                else
                    baseComponents = 3;
            }

            var lookupObj = Dereference(arr.Elements[3]);
            if (lookupObj is PdfString str)
            {
                palette = System.Text.Encoding.Latin1.GetBytes(str.Value);
            }
            else if (lookupObj is PdfDictionary streamDict && streamDict.Stream != null)
            {
                streamDict.Stream.TryUncompress();
                palette = streamDict.Stream.Value ?? Array.Empty<byte>();
            }
        }

        byte[] rgb = new byte[width * height * 3];
        int pixelIdx = 0;
        int stride = (width * bpc + 7) / 8;

        for (int y = 0; y < height; y++)
        {
            int rowStart = y * stride;
            for (int x = 0; x < width; x++)
            {
                int index = 0;
                if (bpc == 8)
                {
                    int byteIdx = rowStart + x;
                    if (byteIdx < data.Length) index = data[byteIdx];
                }
                else if (bpc == 4)
                {
                    int byteIdx = rowStart + (x / 2);
                    if (byteIdx < data.Length)
                    {
                        index = (x % 2 == 0) ? (data[byteIdx] >> 4) : (data[byteIdx] & 0x0F);
                    }
                }
                else if (bpc == 1)
                {
                    int byteIdx = rowStart + (x / 8);
                    if (byteIdx < data.Length)
                    {
                        index = (data[byteIdx] >> (7 - (x % 8))) & 1;
                    }
                }

                int palOffset = index * baseComponents;
                if (baseComponents == 3 && palOffset + 2 < palette.Length)
                {
                    rgb[pixelIdx * 3 + 0] = palette[palOffset];
                    rgb[pixelIdx * 3 + 1] = palette[palOffset + 1];
                    rgb[pixelIdx * 3 + 2] = palette[palOffset + 2];
                }
                else if (baseComponents == 1 && palOffset < palette.Length)
                {
                    byte g = palette[palOffset];
                    rgb[pixelIdx * 3 + 0] = g;
                    rgb[pixelIdx * 3 + 1] = g;
                    rgb[pixelIdx * 3 + 2] = g;
                }
                else
                {
                    byte g = (byte)(index * (255 / Math.Max(1, (1 << bpc) - 1)));
                    rgb[pixelIdx * 3 + 0] = g;
                    rgb[pixelIdx * 3 + 1] = g;
                    rgb[pixelIdx * 3 + 2] = g;
                }

                pixelIdx++;
            }
        }

        return rgb;
    }
}


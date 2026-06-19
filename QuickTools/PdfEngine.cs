using System;
using System.Collections.Generic;
using System.IO;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using PdfSharp.Pdf.Security;
using PdfSharp.Pdf.Advanced;
using ImageMagick;

namespace ImageConverter;

/// <summary>
/// A high-performance PDF manipulation utility engine using PDFsharp.
/// </summary>
internal static class PdfEngine
{
    /// <summary>
    /// Merges multiple PDF files into a single output PDF document.
    /// </summary>
    public static void MergeFiles(IEnumerable<string> sourceFiles, string destinationPath)
    {
        using (var outputDocument = new PdfDocument())
        {
            foreach (var file in sourceFiles)
            {
                using (var inputDocument = PdfReader.Open(file, PdfDocumentOpenMode.Import))
                {
                    int count = inputDocument.PageCount;
                    for (int idx = 0; idx < count; idx++)
                    {
                        var page = inputDocument.Pages[idx];
                        outputDocument.AddPage(page);
                    }
                }
            }
            outputDocument.Save(destinationPath);
        }
    }

    /// <summary>
    /// Extracts a specific range of pages from a PDF and saves them to a new document.
    /// </summary>
    public static void ExtractPages(string sourceFile, string destinationPath, string pageRange)
    {
        var pagesToKeep = ParsePageRange(pageRange);
        if (pagesToKeep.Count == 0)
        {
            throw new ArgumentException("No valid pages specified in the page range input.");
        }

        using (var inputDocument = PdfReader.Open(sourceFile, PdfDocumentOpenMode.Import))
        using (var outputDocument = new PdfDocument())
        {
            int totalPages = inputDocument.PageCount;
            foreach (int pageNum in pagesToKeep)
            {
                if (pageNum >= 1 && pageNum <= totalPages)
                {
                    outputDocument.AddPage(inputDocument.Pages[pageNum - 1]);
                }
            }
            outputDocument.Save(destinationPath);
        }
    }

    /// <summary>
    /// Inserts a blank page into a PDF document after the specified page number.
    /// </summary>
    public static void InsertBlankPage(string sourceFile, string destinationPath, int afterPage)
    {
        using (var inputDocument = PdfReader.Open(sourceFile, PdfDocumentOpenMode.Import))
        using (var outputDocument = new PdfDocument())
        {
            int totalPages = inputDocument.PageCount;
            
            // Handle edge case: inserting at the very beginning (page 0)
            if (afterPage == 0)
            {
                outputDocument.AddPage();
            }

            for (int idx = 0; idx < totalPages; idx++)
            {
                outputDocument.AddPage(inputDocument.Pages[idx]);
                if (idx + 1 == afterPage)
                {
                    outputDocument.AddPage();
                }
            }

            // Handle edge case: inserting beyond the document length
            if (afterPage > totalPages)
            {
                outputDocument.AddPage();
            }

            outputDocument.Save(destinationPath);
        }
    }

    /// <summary>
    /// Encrypts a PDF file with a password required to open the document.
    /// </summary>
    public static void EncryptFile(string sourceFile, string destinationPath, string password)
    {
        using (var inputDocument = PdfReader.Open(sourceFile, PdfDocumentOpenMode.Import))
        using (var outputDocument = new PdfDocument())
        {
            int totalPages = inputDocument.PageCount;
            for (int idx = 0; idx < totalPages; idx++)
            {
                outputDocument.AddPage(inputDocument.Pages[idx]);
            }

            PdfSecuritySettings securitySettings = outputDocument.SecuritySettings;
            
            if (!string.IsNullOrEmpty(password))
            {
                securitySettings.UserPassword = password;
            }

            // Standard secure restrictions
            securitySettings.PermitPrint = true;
            securitySettings.PermitModifyDocument = false;
            securitySettings.PermitExtractContent = false;

            outputDocument.Save(destinationPath);
        }
    }

    /// <summary>
    /// Converts a sequence of images into a single PDF document.
    /// Each image is placed on its own page, scaled to fit the page.
    /// </summary>
    public static void ConvertImagesToPdf(IEnumerable<string> imagePaths, string destinationPath)
    {
        using (var outputDocument = new PdfDocument())
        {
            foreach (var imgPath in imagePaths)
            {
                if (!File.Exists(imgPath)) continue;

                var page = outputDocument.AddPage();
                using (var image = XImage.FromFile(imgPath))
                {
                    double width = image.PointWidth;
                    double height = image.PointHeight;
                    page.Width = XUnit.FromPoint(width);
                    page.Height = XUnit.FromPoint(height);

                    using (var gfx = XGraphics.FromPdfPage(page))
                    {
                        gfx.DrawImage(image, 0, 0, width, height);
                    }
                }
            }
            outputDocument.Save(destinationPath);
        }
    }

    /// <summary>
    /// Rotates specific or all pages of a PDF document by a given angle (90, 180, or 270 degrees).
    /// </summary>
    public static void RotatePages(string sourceFile, string destinationPath, int rotationAngle, string pageRange)
    {
        if (rotationAngle != 90 && rotationAngle != 180 && rotationAngle != 270 && rotationAngle != 0)
        {
            throw new ArgumentException("Rotation angle must be a multiple of 90 (0, 90, 180, 270).");
        }

        using (var inputDocument = PdfReader.Open(sourceFile, PdfDocumentOpenMode.Import))
        using (var outputDocument = new PdfDocument())
        {
            int totalPages = inputDocument.PageCount;
            HashSet<int>? pagesToRotate = null;
            if (!string.IsNullOrWhiteSpace(pageRange) && !pageRange.Equals("all", StringComparison.OrdinalIgnoreCase) && !pageRange.Equals("wszystkie", StringComparison.OrdinalIgnoreCase))
            {
                pagesToRotate = new HashSet<int>(ParsePageRange(pageRange));
            }

            for (int idx = 0; idx < totalPages; idx++)
            {
                var page = outputDocument.AddPage(inputDocument.Pages[idx]);
                int pageNum = idx + 1;
                if (pagesToRotate == null || pagesToRotate.Contains(pageNum))
                {
                    page.Rotate = (page.Rotate + rotationAngle) % 360;
                }
            }
            outputDocument.Save(destinationPath);
        }
    }

    /// <summary>
    /// Compresses content streams and structures in a PDF document to reduce file size, optionally stripping metadata.
    /// </summary>
    public static void CompressPdf(string sourceFile, string destinationPath, bool stripMetadata, int compressionRatio)
    {
        using (var inputDocument = PdfReader.Open(sourceFile, PdfDocumentOpenMode.Import))
        using (var outputDocument = new PdfDocument())
        {
            outputDocument.Options.CompressContentStreams = true;
            outputDocument.Options.NoCompression = false;

            int totalPages = inputDocument.PageCount;
            for (int idx = 0; idx < totalPages; idx++)
            {
                outputDocument.AddPage(inputDocument.Pages[idx]);
            }

            if (stripMetadata)
            {
                try { outputDocument.Info.Title = string.Empty; } catch { }
                try { outputDocument.Info.Author = string.Empty; } catch { }
                try { outputDocument.Info.Subject = string.Empty; } catch { }
                try { outputDocument.Info.Keywords = string.Empty; } catch { }
                try { outputDocument.Info.Creator = string.Empty; } catch { }
                try { outputDocument.Info.Elements.Remove("/Producer"); } catch { }
                try { outputDocument.Info.Elements.Remove("/CreationDate"); } catch { }
                try { outputDocument.Info.Elements.Remove("/ModDate"); } catch { }
            }

            CompressPdfImages(outputDocument, compressionRatio);

            outputDocument.Save(destinationPath);
        }
    }

    private static PdfItem Dereference(PdfItem item)
    {
        if (item is PdfReference reference)
        {
            return reference.Value;
        }
        return item;
    }

    private static bool MatchName(string name, string expected)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (name.StartsWith("/"))
        {
            return name.Substring(1).Equals(expected, StringComparison.OrdinalIgnoreCase);
        }
        return name.Equals(expected, StringComparison.OrdinalIgnoreCase);
    }

    private static int GetColorSpaceComponents(PdfItem colorSpaceItem)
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
                    var iccStream = Dereference(arr.Elements[1]) as PdfDictionary;
                    if (iccStream != null)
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
        return 3; // Default fallback to RGB
    }

    private static bool IsIndexedColorSpace(PdfItem colorSpaceItem)
    {
        colorSpaceItem = Dereference(colorSpaceItem);
        if (colorSpaceItem is PdfName name && (MatchName(name.Value, "Indexed") || MatchName(name.Value, "I")))
        {
            return true;
        }
        if (colorSpaceItem is PdfArray arr && arr.Elements.Count > 0)
        {
            var first = Dereference(arr.Elements[0]);
            if (first is PdfName typeName && (MatchName(typeName.Value, "Indexed") || MatchName(typeName.Value, "I")))
            {
                return true;
            }
        }
        return false;
    }

    private static int PaethPredictor(int a, int b, int c)
    {
        int p = a + b - c;
        int pa = Math.Abs(p - a);
        int pb = Math.Abs(p - b);
        int pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc)
            return a;
        else if (pb <= pc)
            return b;
        else
            return c;
    }

    private static byte[] DecodePngPredictor(byte[] input, int width, int height, int colors, int bitsPerComponent)
    {
        int bytesPerScanline = (width * colors * bitsPerComponent + 7) / 8;
        int bpp = (colors * bitsPerComponent + 7) / 8;
        if (bpp < 1) bpp = 1;

        int scanlineLength = bytesPerScanline + 1;
        byte[] output = new byte[height * bytesPerScanline];
        byte[] priorRow = new byte[bytesPerScanline];
        byte[] currentRow = new byte[bytesPerScanline];

        for (int y = 0; y < height; y++)
        {
            int inputOffset = y * scanlineLength;
            if (inputOffset >= input.Length)
                break;

            byte filterType = input[inputOffset];
            int dataOffset = inputOffset + 1;

            for (int x = 0; x < bytesPerScanline; x++)
            {
                byte filtered = (dataOffset + x < input.Length) ? input[dataOffset + x] : (byte)0;
                int left = (x >= bpp) ? currentRow[x - bpp] : 0;
                int above = priorRow[x];
                int aboveLeft = (x >= bpp) ? priorRow[x - bpp] : 0;

                int predicted = 0;
                switch (filterType)
                {
                    case 0: // None
                        predicted = 0;
                        break;
                    case 1: // Sub
                        predicted = left;
                        break;
                    case 2: // Up
                        predicted = above;
                        break;
                    case 3: // Average
                        predicted = (left + above) / 2;
                        break;
                    case 4: // Paeth
                        predicted = PaethPredictor(left, above, aboveLeft);
                        break;
                }

                currentRow[x] = (byte)((filtered + predicted) & 0xFF);
            }

            Array.Copy(currentRow, 0, output, y * bytesPerScanline, bytesPerScanline);
            Array.Copy(currentRow, priorRow, bytesPerScanline);
        }

        return output;
    }

    private static byte[] DecodeTiffPredictor(byte[] input, int width, int height, int colors, int bitsPerComponent)
    {
        int bytesPerScanline = (width * colors * bitsPerComponent + 7) / 8;
        int stride = (colors * bitsPerComponent + 7) / 8;
        if (stride < 1) stride = 1;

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

    private static void CompressPdfImages(PdfDocument document, int compressionRatio)
    {
        string appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuickTools");
        try { Directory.CreateDirectory(appDataDir); } catch {}
        string logPath = Path.Combine(appDataDir, "pdf_compress_debug.log");
        try { File.WriteAllText(logPath, $"PDF Image Compression Debug Log - {DateTime.Now}\n"); } catch {}

        int quality = Math.Clamp(101 - compressionRatio, 30, 95);
        int maxDim = 1500;
        if (compressionRatio <= 10) maxDim = 3000;
        else if (compressionRatio <= 30) maxDim = 2000;
        else if (compressionRatio <= 60) maxDim = 1500;
        else if (compressionRatio <= 85) maxDim = 1000;
        else maxDim = 800;

        try
        {
            var objects = document.Internals.GetAllObjects();
            int imgIdx = 0;
            foreach (var obj in objects)
            {
                if (obj is PdfDictionary dict)
                {
                    var subtype = dict.Elements.GetName("/Subtype");
                    if (subtype == "/Image")
                    {
                        imgIdx++;
                        if (dict.Elements.GetBoolean("/ImageMask"))
                        {
                            try { File.AppendAllText(logPath, $"Image {imgIdx}: Skipped (ImageMask)\n"); } catch {}
                            continue;
                        }

                        var filter = dict.Elements.GetName("/Filter");
                        if (dict.Stream == null)
                        {
                            try { File.AppendAllText(logPath, $"Image {imgIdx}: Skipped (Stream is null)\n"); } catch {}
                            continue;
                        }

                        byte[] rawBytes = dict.Stream.Value;
                        try { File.AppendAllText(logPath, $"Image {imgIdx}: Filter={filter}, Length={rawBytes.Length}\n"); } catch {}

                        try
                        {
                            var streamType = dict.Stream.GetType();
                            var fields = streamType.GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
                            foreach (var f in fields)
                            {
                                var val = f.GetValue(dict.Stream);
                                string valStr = val == null ? "null" : (val is byte[] b ? $"byte[{b.Length}]" : (val.ToString() ?? "null"));
                                File.AppendAllText(logPath, $"  Field: {f.Name} = {valStr}\n");
                            }
                        }
                        catch (Exception ex)
                        {
                            try { File.AppendAllText(logPath, $"  Reflection failed: {ex.Message}\n"); } catch {}
                        }

                        // Case 1: Already JPEG
                        if (filter == "/DCTDecode")
                        {
                            try
                            {
                                using (var image = new MagickImage(rawBytes))
                                {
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
                                        try { File.AppendAllText(logPath, $"Image {imgIdx}: JPEG compressed from {rawBytes.Length} to {compressed.Length}\n"); } catch {}
                                    }
                                    else
                                    {
                                        try { File.AppendAllText(logPath, $"Image {imgIdx}: JPEG kept original (compressed size {compressed.Length} >= raw size {rawBytes.Length})\n"); } catch {}
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                try { File.AppendAllText(logPath, $"Image {imgIdx}: JPEG compression failed: {ex.Message}\n"); } catch {}
                            }
                        }
                        // Case 2: FlateDecode
                        else if (filter == "/FlateDecode")
                        {
                            try
                            {
                                int predictor = 1;
                                int bpcParam = 8;
                                int colorsParam = 1;

                                PdfDictionary? decodeParms = null;
                                var decodeParmsItem = dict.Elements["/DecodeParms"];
                                if (decodeParmsItem is PdfReference reference)
                                {
                                    decodeParmsItem = reference.Value;
                                }
                                if (decodeParmsItem is PdfDictionary d)
                                {
                                    decodeParms = d;
                                }
                                else if (decodeParmsItem is PdfArray arr && arr.Elements.Count > 0)
                                {
                                    var first = arr.Elements[0];
                                    if (first is PdfReference r) first = r.Value;
                                    decodeParms = first as PdfDictionary;
                                }

                                if (decodeParms != null)
                                {
                                    if (decodeParms.Elements.ContainsKey("/Predictor"))
                                        predictor = decodeParms.Elements.GetInteger("/Predictor");
                                    if (decodeParms.Elements.ContainsKey("/BitsPerComponent"))
                                        bpcParam = decodeParms.Elements.GetInteger("/BitsPerComponent");
                                    if (decodeParms.Elements.ContainsKey("/Colors"))
                                        colorsParam = decodeParms.Elements.GetInteger("/Colors");
                                }

                                if (dict.Elements.ContainsKey("/BitsPerComponent"))
                                {
                                    var bpcObj = dict.Elements["/BitsPerComponent"];
                                    if (bpcObj is PdfInteger pi)
                                        bpcParam = pi.Value;
                                }

                                var csObj = dict.Elements["/ColorSpace"];
                                if (csObj != null)
                                {
                                    colorsParam = GetColorSpaceComponents(csObj);
                                    if (IsIndexedColorSpace(csObj))
                                    {
                                        try { File.AppendAllText(logPath, $"Image {imgIdx}: Flate skipped (Indexed ColorSpace)\n"); } catch {}
                                        continue;
                                    }
                                }
                                else
                                {
                                    try { File.AppendAllText(logPath, $"Image {imgIdx}: Flate skipped (ColorSpace is null)\n"); } catch {}
                                    continue;
                                }

                                if (bpcParam != 8)
                                {
                                    try { File.AppendAllText(logPath, $"Image {imgIdx}: Flate skipped (bpcParam={bpcParam} != 8)\n"); } catch {}
                                    continue;
                                }

                                string mapping = "";
                                if (colorsParam == 3) mapping = "RGB";
                                else if (colorsParam == 1) mapping = "I";
                                else if (colorsParam == 4) mapping = "CMYK";

                                if (string.IsNullOrEmpty(mapping))
                                {
                                    try { File.AppendAllText(logPath, $"Image {imgIdx}: Flate skipped (Unsupported mapping for colorsParam={colorsParam})\n"); } catch {}
                                    continue;
                                }

                                try { File.AppendAllText(logPath, $"Image {imgIdx}: Flate Info: Width={dict.Elements.GetInteger("/Width")}, Height={dict.Elements.GetInteger("/Height")}, Colors={colorsParam}, Predictor={predictor}\n"); } catch {}

                                dict.Stream.TryUnfilter();
                                byte[] predictedBytes = dict.Stream.Value;
                                if (predictedBytes == null || predictedBytes.Length == 0)
                                {
                                    try { File.AppendAllText(logPath, $"Image {imgIdx}: Flate skipped (Unfiltered bytes null/empty)\n"); } catch {}
                                    continue;
                                }

                                var width = dict.Elements.GetInteger("/Width");
                                var height = dict.Elements.GetInteger("/Height");
                                if (width <= 0 || height <= 0)
                                {
                                    try { File.AppendAllText(logPath, $"Image {imgIdx}: Flate skipped (Invalid width={width} or height={height})\n"); } catch {}
                                    continue;
                                }

                                byte[] decodedBytes;
                                if (predictor == 2)
                                {
                                    decodedBytes = DecodeTiffPredictor(predictedBytes, width, height, colorsParam, bpcParam);
                                }
                                else if (predictor >= 10)
                                {
                                    decodedBytes = DecodePngPredictor(predictedBytes, width, height, colorsParam, bpcParam);
                                }
                                else
                                {
                                    decodedBytes = predictedBytes;
                                }

                                var pixelStorage = new PixelReadSettings((uint)width, (uint)height, StorageType.Char, mapping);
                                using (var image = new MagickImage(decodedBytes, pixelStorage))
                                {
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
                                        try { File.AppendAllText(logPath, $"Image {imgIdx}: Flate compressed and converted to JPEG from {rawBytes.Length} to {compressed.Length}\n"); } catch {}
                                    }
                                    else
                                    {
                                        try { File.AppendAllText(logPath, $"Image {imgIdx}: Flate kept original (compressed size {compressed.Length} >= raw size {rawBytes.Length})\n"); } catch {}
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                try { File.AppendAllText(logPath, $"Image {imgIdx}: Flate processing failed: {ex.Message}\nStacktrace: {ex.StackTrace}\n"); } catch {}
                                try
                                {
                                    dict.Stream.Value = rawBytes;
                                    dict.Elements.SetInteger("/Length", rawBytes.Length);
                                    dict.Elements.SetName("/Filter", filter);
                                }
                                catch { }
                            }
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            try { File.AppendAllText(logPath, $"General failure: {ex.Message}\n"); } catch {}
        }
    }

    /// <summary>
    /// Parses a string expression of page ranges like "1-3, 5, 7-10" into a list of page integers.
    /// </summary>
    private static List<int> ParsePageRange(string pageRange)
    {
        var pages = new List<int>();
        var parts = pageRange.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var part in parts)
        {
            if (part.Contains('-'))
            {
                var rangeParts = part.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (rangeParts.Length == 2 && int.TryParse(rangeParts[0], out int start) && int.TryParse(rangeParts[1], out int end))
                {
                    for (int i = Math.Min(start, end); i <= Math.Max(start, end); i++)
                    {
                        pages.Add(i);
                    }
                }
            }
            else if (int.TryParse(part, out int val))
            {
                pages.Add(val);
            }
        }
        return pages;
    }
}

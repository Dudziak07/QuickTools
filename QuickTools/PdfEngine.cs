using System;
using System.Collections.Generic;
using System.IO;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using PdfSharp.Pdf.Security;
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
    public static void CompressPdf(string sourceFile, string destinationPath, bool stripMetadata)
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

            CompressPdfImages(outputDocument);

            outputDocument.Save(destinationPath);
        }
    }

    private static void CompressPdfImages(PdfDocument document)
    {
        try
        {
            var objects = document.Internals.GetAllObjects();
            foreach (var obj in objects)
            {
                if (obj is PdfDictionary dict)
                {
                    var subtype = dict.Elements.GetName("/Subtype");
                    if (subtype == "/Image")
                    {
                        var filter = dict.Elements.GetName("/Filter");
                        if (dict.Stream == null) continue;

                        byte[] rawBytes = dict.Stream.Value;

                        // Case 1: Already JPEG
                        if (filter == "/DCTDecode")
                        {
                            try
                            {
                                using (var image = new MagickImage(rawBytes))
                                {
                                    bool modified = false;

                                    // Downsample if image is extremely large (e.g., scan/photo)
                                    if (image.Width > 1500 || image.Height > 1500)
                                    {
                                        image.Resize(new MagickGeometry(1500, 1500) { Greater = true });
                                        modified = true;
                                    }

                                    // Apply high-efficiency visually lossless JPEG compression (quality 75)
                                    image.Quality = 75;

                                    byte[] compressed = image.ToByteArray(MagickFormat.Jpeg);
                                    if (compressed.Length < rawBytes.Length || modified)
                                    {
                                        dict.Stream.Value = compressed;
                                        dict.Elements.SetInteger("/Length", compressed.Length);
                                    }
                                }
                            }
                            catch
                            {
                                // Fail silently and keep original image
                            }
                        }
                        // Case 2: FlateDecode (often screenshots, PNGs or raw lossless images)
                        else if (filter == "/FlateDecode")
                        {
                            try
                            {
                                // Check if there is a predictor
                                bool hasPredictor = false;
                                var decodeParms = dict.Elements.GetDictionary("/DecodeParms");
                                if (decodeParms != null)
                                {
                                    var predictor = decodeParms.Elements.GetInteger("/Predictor");
                                    if (predictor > 1)
                                    {
                                        hasPredictor = true;
                                    }
                                }

                                // If there is no predictor, we can try to extract raw pixels and compress them!
                                if (!hasPredictor)
                                {
                                    // Let PDFsharp decode the Flate stream in place
                                    dict.Stream.TryUnfilter();
                                    byte[] decodedBytes = dict.Stream.Value;

                                    var width = dict.Elements.GetInteger("/Width");
                                    var height = dict.Elements.GetInteger("/Height");
                                    var colorSpace = dict.Elements.GetName("/ColorSpace");

                                    if (width > 0 && height > 0 && decodedBytes != null)
                                    {
                                        // Map PDF color space to ImageMagick pixel mapping
                                        string mapping = "";
                                        if (colorSpace == "/DeviceRGB") mapping = "RGB";
                                        else if (colorSpace == "/DeviceGray") mapping = "I";
                                        else if (colorSpace == "/DeviceCMYK") mapping = "CMYK";

                                        if (!string.IsNullOrEmpty(mapping))
                                        {
                                            var pixelStorage = new PixelReadSettings((uint)width, (uint)height, StorageType.Char, mapping);
                                            using (var image = new MagickImage(decodedBytes, pixelStorage))
                                            {
                                                bool modified = false;
                                                if (image.Width > 1500 || image.Height > 1500)
                                                {
                                                    image.Resize(new MagickGeometry(1500, 1500) { Greater = true });
                                                    modified = true;
                                                }

                                                image.Quality = 75;
                                                byte[] compressed = image.ToByteArray(MagickFormat.Jpeg);

                                                if (compressed.Length < rawBytes.Length || modified)
                                                {
                                                    // Convert the PDF dictionary from FlateDecode to DCTDecode
                                                    dict.Stream.Value = compressed;
                                                    dict.Elements.SetInteger("/Length", compressed.Length);
                                                    dict.Elements.SetName("/Filter", "/DCTDecode");
                                                    dict.Elements.Remove("/DecodeParms"); // Remove Flate parameters
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                            catch
                            {
                                // Fail silently, restore the rawBytes if we modified the stream value or filters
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
        catch
        {
            // Fail silently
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

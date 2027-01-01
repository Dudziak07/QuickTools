using System.Collections.Frozen;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Xml;
using ImageMagick;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Common;
using QuickTools.Core.Models;

namespace QuickTools.Core.Services;

/// <summary>
/// Unified implementation of <see cref="IFileCompressionService"/> coordinating format-specific engines.
/// </summary>
public class FileCompressionService : IFileCompressionService
{
    private readonly IPdfService _pdfService;
    private readonly IImageService _imageService;
    private readonly IVideoService _videoService;
    private readonly ILogger<FileCompressionService> _logger;

    private static readonly FrozenSet<string> OfficeExtensions = new[]
    {
        ".docx", ".xlsx", ".pptx"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> CodeExtensions = new[]
    {
        ".json", ".xml", ".html", ".css", ".js"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public FileCompressionService(
        IPdfService pdfService,
        IImageService imageService,
        IVideoService videoService,
        ILogger<FileCompressionService>? logger = null)
    {
        _pdfService = pdfService ?? throw new ArgumentNullException(nameof(pdfService));
        _imageService = imageService ?? throw new ArgumentNullException(nameof(imageService));
        _videoService = videoService ?? throw new ArgumentNullException(nameof(videoService));
        _logger = logger ?? NullLogger<FileCompressionService>.Instance;
    }

    /// <inheritdoc />
    public bool CanCompress(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return false;
        string ext = Path.GetExtension(filePath);

        return ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase) ||
               ext.Equals(".svg", StringComparison.OrdinalIgnoreCase) ||
               ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ||
               OfficeExtensions.Contains(ext) ||
               CodeExtensions.Contains(ext) ||
               _imageService.SupportedExtensions.Contains(ext);
    }

    /// <inheritdoc />
    public async Task<CompressionResult> CompressAsync(
        string sourcePath,
        string destinationPath,
        CompressionOptions options,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        ArgumentNullException.ThrowIfNull(options);

        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("Source file not found.", sourcePath);
        }

        string ext = Path.GetExtension(sourcePath);

        if (ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return await _pdfService.CompressPdfAsync(sourcePath, destinationPath, options, cancellationToken);
        }

        if (_imageService.SupportedExtensions.Contains(ext))
        {
            return await _imageService.CompressImageAsync(sourcePath, destinationPath, options, cancellationToken);
        }

        if (ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase))
        {
            return await _videoService.CompressVideoAsync(sourcePath, destinationPath, options, progress, cancellationToken);
        }

        if (ext.Equals(".svg", StringComparison.OrdinalIgnoreCase))
        {
            return await CompressSvgAsync(sourcePath, destinationPath, options, cancellationToken);
        }

        if (OfficeExtensions.Contains(ext))
        {
            return await CompressOfficeAsync(sourcePath, destinationPath, options, cancellationToken);
        }

        if (CodeExtensions.Contains(ext))
        {
            return await CompressCodeAsync(sourcePath, destinationPath, ext.ToLowerInvariant(), options, cancellationToken);
        }

        throw new NotSupportedException($"File format '{ext}' is not supported for compression.");
    }

    private static async Task<CompressionResult> CompressSvgAsync(
        string sourcePath,
        string destinationPath,
        CompressionOptions options,
        CancellationToken ct)
    {
        long originalSize = new FileInfo(sourcePath).Length;
        string tempFile = TempFileManager.CreateTempFilePath(".svg");

        try
        {
            await Task.Run(() =>
            {
                var xmlDoc = new XmlDocument();
                xmlDoc.Load(sourcePath);

                if (options.StripMetadata)
                {
                    RemoveXmlComments(xmlDoc);

                    var nsmgr = new XmlNamespaceManager(xmlDoc.NameTable);
                    nsmgr.AddNamespace("svg", "http://www.w3.org/2000/svg");
                    var metadataNodes = xmlDoc.SelectNodes("//svg:metadata", nsmgr);
                    if (metadataNodes != null)
                    {
                        foreach (XmlNode node in metadataNodes)
                        {
                            node.ParentNode?.RemoveChild(node);
                        }
                    }

                    if (xmlDoc.DocumentElement != null)
                    {
                        CleanEditorAttributes(xmlDoc.DocumentElement);
                    }
                }

                var settings = new XmlWriterSettings
                {
                    Indent = false,
                    NewLineOnAttributes = false,
                    OmitXmlDeclaration = false,
                    NewLineChars = string.Empty,
                    NewLineHandling = NewLineHandling.None
                };

                using var writer = XmlWriter.Create(tempFile, settings);
                xmlDoc.Save(writer);
            }, ct);

            return FinalizeCompression(sourcePath, destinationPath, tempFile, originalSize);
        }
        finally
        {
            if (File.Exists(tempFile)) try { File.Delete(tempFile); } catch { }
        }
    }

    private async Task<CompressionResult> CompressOfficeAsync(
        string sourcePath,
        string destinationPath,
        CompressionOptions options,
        CancellationToken ct)
    {
        long originalSize = new FileInfo(sourcePath).Length;
        string tempFile = TempFileManager.CreateTempFilePath(".tmp");

        try
        {
            await Task.Run(() =>
            {
                using var sourceStream = File.OpenRead(sourcePath);
                using var destStream = File.Create(tempFile);
                using var sourceArchive = new ZipArchive(sourceStream, ZipArchiveMode.Read);
                using var destArchive = new ZipArchive(destStream, ZipArchiveMode.Create);

                foreach (var entry in sourceArchive.Entries)
                {
                    ct.ThrowIfCancellationRequested();
                    if (entry.Length == 0) continue;

                    var newEntry = destArchive.CreateEntry(entry.FullName, CompressionLevel.SmallestSize);

                    using var sourceEntryStream = entry.Open();
                    using var destEntryStream = newEntry.Open();

                    string nameLower = entry.FullName.ToLowerInvariant();
                    bool isMedia = nameLower.StartsWith("word/media/") ||
                                   nameLower.StartsWith("ppt/media/") ||
                                   nameLower.StartsWith("xl/media/");

                    if (options.StripMetadata && entry.FullName == "docProps/core.xml")
                    {
                        StripOfficeCoreProperties(sourceEntryStream, destEntryStream);
                    }
                    else if (isMedia && (nameLower.EndsWith(".png") || nameLower.EndsWith(".jpg") || nameLower.EndsWith(".jpeg") || nameLower.EndsWith(".webp")))
                    {
                        CompressOfficeMedia(sourceEntryStream, destEntryStream, options);
                    }
                    else if (entry.FullName.EndsWith(".xml") || entry.FullName.EndsWith(".rels"))
                    {
                        CompressXmlEntry(sourceEntryStream, destEntryStream);
                    }
                    else
                    {
                        sourceEntryStream.CopyTo(destEntryStream);
                    }
                }
            }, ct);

            return FinalizeCompression(sourcePath, destinationPath, tempFile, originalSize);
        }
        finally
        {
            if (File.Exists(tempFile)) try { File.Delete(tempFile); } catch { }
        }
    }

    private static void StripOfficeCoreProperties(Stream source, Stream destination)
    {
        try
        {
            var xmlDoc = new XmlDocument();
            xmlDoc.Load(source);

            var nsmgr = new XmlNamespaceManager(xmlDoc.NameTable);
            nsmgr.AddNamespace("cp", "http://schemas.openxmlformats.org/package/2006/metadata/core-properties");
            nsmgr.AddNamespace("dc", "http://purl.org/dc/elements/1.1/");
            nsmgr.AddNamespace("dcterms", "http://purl.org/dc/terms/");

            ClearXmlText(xmlDoc.SelectSingleNode("//dc:creator", nsmgr));
            ClearXmlText(xmlDoc.SelectSingleNode("//cp:lastModifiedBy", nsmgr));
            ClearXmlText(xmlDoc.SelectSingleNode("//cp:revision", nsmgr));
            ClearXmlText(xmlDoc.SelectSingleNode("//dcterms:created", nsmgr));
            ClearXmlText(xmlDoc.SelectSingleNode("//dcterms:modified", nsmgr));

            xmlDoc.Save(destination);
        }
        catch
        {
            source.Position = 0;
            source.CopyTo(destination);
        }
    }

    private static void CompressOfficeMedia(Stream source, Stream destination, CompressionOptions options)
    {
        try
        {
            using var ms = new MemoryStream();
            source.CopyTo(ms);
            byte[] originalBytes = ms.ToArray();

            using var image = new MagickImage(originalBytes);
            if (options.StripMetadata)
            {
                image.Strip();
            }

            if (image.Format == MagickFormat.Png)
            {
                image.Settings.SetDefine(MagickFormat.Png, "compression-level", "9");
            }
            else if (image.Format is MagickFormat.Jpeg or MagickFormat.Jpg)
            {
                image.Quality = (uint)Math.Clamp(101 - options.CompressionRatio, 60, 95);
            }

            byte[] compressedBytes = image.ToByteArray();
            if (compressedBytes.Length < originalBytes.Length)
            {
                destination.Write(compressedBytes, 0, compressedBytes.Length);
            }
            else
            {
                destination.Write(originalBytes, 0, originalBytes.Length);
            }
        }
        catch
        {
            source.Position = 0;
            source.CopyTo(destination);
        }
    }

    private static void CompressXmlEntry(Stream source, Stream destination)
    {
        try
        {
            var xmlDoc = new XmlDocument();
            xmlDoc.Load(source);
            var settings = new XmlWriterSettings { Indent = false, NewLineHandling = NewLineHandling.None };
            using var writer = XmlWriter.Create(destination, settings);
            xmlDoc.Save(writer);
        }
        catch
        {
            source.Position = 0;
            source.CopyTo(destination);
        }
    }

    private static async Task<CompressionResult> CompressCodeAsync(
        string sourcePath,
        string destinationPath,
        string extension,
        CompressionOptions options,
        CancellationToken ct)
    {
        long originalSize = new FileInfo(sourcePath).Length;
        string tempFile = TempFileManager.CreateTempFilePath(".tmp");

        try
        {
            await Task.Run(() =>
            {
                string content = File.ReadAllText(sourcePath, Encoding.UTF8);

                if (extension == ".json")
                {
                    using var jsonDoc = JsonDocument.Parse(content);
                    using var fileStream = File.Create(tempFile);
                    using var writer = new Utf8JsonWriter(fileStream, new JsonWriterOptions { Indented = false });
                    jsonDoc.WriteTo(writer);
                }
                else if (extension == ".xml")
                {
                    var xmlDoc = new XmlDocument();
                    xmlDoc.LoadXml(content);
                    if (options.StripMetadata)
                    {
                        RemoveXmlComments(xmlDoc);
                    }
                    var settings = new XmlWriterSettings { Indent = false, NewLineHandling = NewLineHandling.None };
                    using var writer = XmlWriter.Create(tempFile, settings);
                    xmlDoc.Save(writer);
                }
                else
                {
                    // Fallback copy for raw text
                    File.Copy(sourcePath, tempFile, true);
                }
            }, ct);

            return FinalizeCompression(sourcePath, destinationPath, tempFile, originalSize);
        }
        finally
        {
            if (File.Exists(tempFile)) try { File.Delete(tempFile); } catch { }
        }
    }

    private static CompressionResult FinalizeCompression(string sourcePath, string destinationPath, string tempFile, long originalSize)
    {
        long compressedSize = new FileInfo(tempFile).Length;
        string destDir = Path.GetDirectoryName(destinationPath) ?? string.Empty;
        if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
        {
            Directory.CreateDirectory(destDir);
        }

        if (compressedSize < originalSize)
        {
            if (File.Exists(destinationPath)) File.Delete(destinationPath);
            File.Move(tempFile, destinationPath);
            return new CompressionResult
            {
                SourcePath = sourcePath,
                DestinationPath = destinationPath,
                OriginalSizeBytes = originalSize,
                CompressedSizeBytes = compressedSize
            };
        }

        if (File.Exists(destinationPath)) File.Delete(destinationPath);
        File.Copy(sourcePath, destinationPath);
        return new CompressionResult
        {
            SourcePath = sourcePath,
            DestinationPath = destinationPath,
            OriginalSizeBytes = originalSize,
            CompressedSizeBytes = originalSize
        };
    }

    private static void RemoveXmlComments(XmlNode node)
    {
        for (int i = node.ChildNodes.Count - 1; i >= 0; i--)
        {
            var child = node.ChildNodes[i];
            if (child == null) continue;

            if (child.NodeType == XmlNodeType.Comment)
            {
                node.RemoveChild(child);
            }
            else
            {
                RemoveXmlComments(child);
            }
        }
    }

    private static void CleanEditorAttributes(XmlElement? element)
    {
        if (element == null) return;

        var attrsToRemove = new List<XmlAttribute>();
        foreach (XmlAttribute attr in element.Attributes)
        {
            if (attr.Prefix is "sodipodi" or "inkscape" || attr.LocalName is "sodipodi" or "inkscape")
            {
                attrsToRemove.Add(attr);
            }
        }

        foreach (var attr in attrsToRemove)
        {
            element.Attributes.Remove(attr);
        }

        foreach (XmlNode child in element.ChildNodes)
        {
            if (child is XmlElement childEl)
            {
                CleanEditorAttributes(childEl);
            }
        }
    }

    private static void ClearXmlText(XmlNode? node)
    {
        if (node != null)
        {
            node.InnerText = string.Empty;
        }
    }
}


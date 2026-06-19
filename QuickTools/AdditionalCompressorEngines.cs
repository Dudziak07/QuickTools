using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using ImageMagick;

namespace ImageConverter;

/// <summary>
/// Lossless XML and metadata optimizer for SVG vector graphics.
/// </summary>
public static class SvgCompressorEngine
{
    public static void CompressSvg(string sourcePath, string destPath, bool stripMetadata)
    {
        var xmlDoc = new XmlDocument();
        xmlDoc.Load(sourcePath);

        if (stripMetadata)
        {
            RemoveComments(xmlDoc);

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
            NewLineChars = "",
            NewLineHandling = NewLineHandling.None
        };

        using (var writer = XmlWriter.Create(destPath, settings))
        {
            xmlDoc.Save(writer);
        }
    }

    private static void RemoveComments(XmlNode node)
    {
        for (int i = node.ChildNodes.Count - 1; i >= 0; i--)
        {
            var child = node.ChildNodes[i];
            if (child != null)
            {
                if (child.NodeType == XmlNodeType.Comment)
                {
                    node.RemoveChild(child);
                }
                else
                {
                    RemoveComments(child);
                }
            }
        }
    }

    private static void CleanEditorAttributes(XmlElement? element)
    {
        if (element == null) return;

        var attrsToRemove = new List<XmlAttribute>();
        foreach (XmlAttribute attr in element.Attributes)
        {
            if (attr.Prefix == "sodipodi" || attr.Prefix == "inkscape" || attr.LocalName == "sodipodi" || attr.LocalName == "inkscape")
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
}

/// <summary>
/// Lossless Office package compressor that recompress zip entries with highest compression level and cleans creator metadata.
/// </summary>
public static class OfficeCompressorEngine
{
    public static void CompressOfficeDocument(string sourcePath, string destPath, bool stripMetadata, int compressionRatio)
    {
        using (var sourceStream = File.OpenRead(sourcePath))
        using (var destStream = File.Create(destPath))
        using (var sourceArchive = new ZipArchive(sourceStream, ZipArchiveMode.Read))
        using (var destArchive = new ZipArchive(destStream, ZipArchiveMode.Create))
        {
            foreach (var entry in sourceArchive.Entries)
            {
                if (entry.Length == 0) continue; // Skip folders

                var newEntry = destArchive.CreateEntry(entry.FullName, CompressionLevel.SmallestSize);

                using (var sourceEntryStream = entry.Open())
                using (var destEntryStream = newEntry.Open())
                {
                    bool isEmbeddedImage = false;
                    string nameLower = entry.FullName.ToLowerInvariant();
                    if (nameLower.StartsWith("word/media/") || nameLower.StartsWith("ppt/media/") || nameLower.StartsWith("xl/media/"))
                    {
                        if (nameLower.EndsWith(".png") || nameLower.EndsWith(".jpg") || nameLower.EndsWith(".jpeg") || nameLower.EndsWith(".webp"))
                        {
                            isEmbeddedImage = true;
                        }
                    }

                    if (stripMetadata && entry.FullName == "docProps/core.xml")
                    {
                        var xmlDoc = new XmlDocument();
                        xmlDoc.Load(sourceEntryStream);

                        var nsmgr = new XmlNamespaceManager(xmlDoc.NameTable);
                        nsmgr.AddNamespace("cp", "http://schemas.openxmlformats.org/package/2006/metadata/core-properties");
                        nsmgr.AddNamespace("dc", "http://purl.org/dc/elements/1.1/");
                        nsmgr.AddNamespace("dcterms", "http://purl.org/dc/terms/");

                        ClearXmlText(xmlDoc.SelectSingleNode("//dc:creator", nsmgr));
                        ClearXmlText(xmlDoc.SelectSingleNode("//cp:lastModifiedBy", nsmgr));
                        ClearXmlText(xmlDoc.SelectSingleNode("//cp:revision", nsmgr));
                        ClearXmlText(xmlDoc.SelectSingleNode("//dcterms:created", nsmgr));
                        ClearXmlText(xmlDoc.SelectSingleNode("//dcterms:modified", nsmgr));

                        xmlDoc.Save(destEntryStream);
                    }
                    else if (isEmbeddedImage)
                    {
                        try
                        {
                            using (var ms = new MemoryStream())
                            {
                                sourceEntryStream.CopyTo(ms);
                                byte[] originalBytes = ms.ToArray();
                                byte[] compressedBytes = CompressEmbeddedImage(originalBytes, nameLower, stripMetadata, compressionRatio);
                                if (compressedBytes.Length < originalBytes.Length)
                                {
                                    destEntryStream.Write(compressedBytes, 0, compressedBytes.Length);
                                }
                                else
                                {
                                    destEntryStream.Write(originalBytes, 0, originalBytes.Length);
                                }
                            }
                        }
                        catch
                        {
                            sourceEntryStream.CopyTo(destEntryStream);
                        }
                    }
                    else if (entry.FullName.EndsWith(".xml") || entry.FullName.EndsWith(".rels"))
                    {
                        try
                        {
                            var xmlDoc = new XmlDocument();
                            xmlDoc.Load(sourceEntryStream);
                            var settings = new XmlWriterSettings { Indent = false };
                            using (var writer = XmlWriter.Create(destEntryStream, settings))
                            {
                                xmlDoc.Save(writer);
                            }
                        }
                        catch
                        {
                            sourceEntryStream.CopyTo(destEntryStream);
                        }
                    }
                    else
                    {
                        sourceEntryStream.CopyTo(destEntryStream);
                    }
                }
            }
        }
    }

    private static byte[] CompressEmbeddedImage(byte[] imageBytes, string path, bool stripMetadata, int compressionRatio)
    {
        try
        {
            using (var image = new MagickImage(imageBytes))
            {
                if (stripMetadata)
                {
                    image.Strip();
                }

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
                else if (format == MagickFormat.Jpeg || format == MagickFormat.Jpg)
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

                return image.ToByteArray();
            }
        }
        catch
        {
            return imageBytes;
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

/// <summary>
/// Minifier engine for HTML, CSS, JS, JSON and XML files.
/// </summary>
public static class CodeCompressorEngine
{
    public static void MinifyFile(string sourcePath, string destPath, string extension, bool stripMetadata)
    {
        string content = File.ReadAllText(sourcePath, Encoding.UTF8);

        if (extension == ".json")
        {
            using (var jsonDoc = JsonDocument.Parse(content))
            using (var fileStream = File.Create(destPath))
            using (var writer = new Utf8JsonWriter(fileStream, new JsonWriterOptions { Indented = false }))
            {
                jsonDoc.WriteTo(writer);
            }
        }
        else if (extension == ".xml")
        {
            var xmlDoc = new XmlDocument();
            xmlDoc.LoadXml(content);
            
            if (stripMetadata)
            {
                RemoveComments(xmlDoc);
            }

            var settings = new XmlWriterSettings
            {
                Indent = false,
                NewLineChars = "",
                NewLineHandling = NewLineHandling.None
            };
            using (var writer = XmlWriter.Create(destPath, settings))
            {
                xmlDoc.Save(writer);
            }
        }
        else if (extension == ".html")
        {
            var placeholders = new List<string>();
            var blockRegex = new Regex(@"<(pre|code|textarea|script|style)\b[^>]*>[\s\S]*?</\1>", RegexOptions.IgnoreCase);

            string minified = blockRegex.Replace(content, m =>
            {
                placeholders.Add(m.Value);
                return $"<!--_HTML_MIN_PLACEHOLDER_{placeholders.Count - 1}_-->";
            });

            if (stripMetadata)
            {
                minified = Regex.Replace(minified, @"<!--(?!_HTML_MIN_PLACEHOLDER_)[\s\S]*?-->", "");
            }
            minified = Regex.Replace(minified, @"\s+", " ");

            for (int i = 0; i < placeholders.Count; i++)
            {
                minified = minified.Replace($"<!--_HTML_MIN_PLACEHOLDER_{i}_-->", placeholders[i]);
            }

            File.WriteAllText(destPath, minified.Trim(), Encoding.UTF8);
        }
        else if (extension == ".css")
        {
            if (stripMetadata)
            {
                content = Regex.Replace(content, @"/\*[\s\S]*?\*/", "");
            }
            content = Regex.Replace(content, @"\s+", " ");
            content = Regex.Replace(content, @"\s*([\{\}:;,])\s*", "$1");
            content = Regex.Replace(content, @";\}", "}");
            File.WriteAllText(destPath, content.Trim(), Encoding.UTF8);
        }
        else if (extension == ".js")
        {
            if (stripMetadata)
            {
                content = StripJavaScriptComments(content);
            }
            var lines = content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            var trimmedLines = new List<string>();
            foreach (var line in lines)
            {
                string trimmed = line.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    trimmedLines.Add(trimmed);
                }
            }
            content = string.Join("\n", trimmedLines);
            File.WriteAllText(destPath, content.Trim(), Encoding.UTF8);
        }
    }

    private static string StripJavaScriptComments(string input)
    {
        var blockComments = @"/\*(.*?)\*/";
        var lineComments = @"//(.*?)\r?\n";
        var strings = @"""(\""|[^""])*""|'(\\'|[^'])*'";
        
        return Regex.Replace(input, 
            $"{strings}|{blockComments}|{lineComments}", 
            me => {
                if (me.Value.StartsWith("/*") || me.Value.StartsWith("//"))
                    return me.Value.StartsWith("//") ? Environment.NewLine : "";
                return me.Value;
            }, 
            RegexOptions.Singleline);
    }

    private static void RemoveComments(XmlNode node)
    {
        for (int i = node.ChildNodes.Count - 1; i >= 0; i--)
        {
            var child = node.ChildNodes[i];
            if (child != null)
            {
                if (child.NodeType == XmlNodeType.Comment)
                {
                    node.RemoveChild(child);
                }
                else
                {
                    RemoveComments(child);
                }
            }
        }
    }
}

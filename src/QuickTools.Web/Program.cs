using System.Globalization;
using System.IO.Compression;
using System.Threading.RateLimiting;
using ImageMagick;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Common;
using QuickTools.Core.Extensions;
using QuickTools.Core.Models;
using Scalar.AspNetCore;
using static EndpointResponseHelper;

var builder = WebApplication.CreateBuilder(args);

// Configure max request size for large files (videos, high-res PDFs up to 500 MB)
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 500 * 1024 * 1024; // 500 MB
});

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 500 * 1024 * 1024; // 500 MB
    options.ValueLengthLimit = 500 * 1024 * 1024;
    options.MultipartHeadersLengthLimit = 64 * 1024;
});

// Register QuickTools Core engines
builder.Services.AddQuickToolsCore();

// Standard ProblemDetails, OpenAPI and Rate Limiter
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(_ =>
        RateLimitPartition.GetConcurrencyLimiter("global", _ => new ConcurrencyLimiterOptions
        {
            PermitLimit = 16,
            QueueLimit = 10,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
        }));
});

// Register background cleaner for temporary processing files
builder.Services.AddHostedService<TempFileJanitorService>();

// Configure CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader()
              .WithExposedHeaders("X-Original-Size", "X-Compressed-Size", "X-Saved-Percent", "X-Saved-Bytes", "Content-Disposition");
    });
});

var app = builder.Build();

app.UseExceptionHandler(handlerApp =>
{
    handlerApp.Run(async context =>
    {
        var feature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerPathFeature>();
        var ex = feature?.Error;
        if (ex is BadHttpRequestException or InvalidDataException or ArgumentException)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new { error = ex.Message });
            return;
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { error = "An internal server error occurred." });
    });
});
app.UseRateLimiter();
app.UseCors("AllowAll");
app.UseDefaultFiles();
app.UseStaticFiles();

// OpenAPI spec & Interactive Scalar UI
app.MapOpenApi();
app.MapScalarApiReference(options =>
{
    options.WithTitle("QuickTools API Reference");
    options.WithTheme(ScalarTheme.Moon);
});

// Clean any leftover temp files on startup
TempFileManager.CleanupOrphanedFiles();

// --- API ENDPOINTS ---

// Healthcheck
app.MapGet("/api/health", ([FromServices] IVideoService videoService) => Results.Ok(new
{
    status = "healthy",
    version = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "1.2.1",
    framework = ".NET 11",
    ffmpegAvailable = videoService.IsAvailable(),
    videoGpuEncoder = videoService.DetectHardwareEncoder(),
    timestamp = DateTime.UtcNow
}));

// Single file compression endpoint
app.MapPost("/api/compress", async (
    [FromForm] IFormFile? file,
    [FromForm] int? ratio,
    [FromForm] bool? stripMetadata,
    [FromForm] bool? useGpu,
    [FromForm] string? videoCodec,
    [FromForm] string? destinationDir,
    [FromServices] IFileCompressionService compressionService,
    CancellationToken ct) =>
{
    if (file == null || file.Length == 0)
    {
        return Results.BadRequest(new { error = "No file uploaded." });
    }

    if (!compressionService.CanCompress(file.FileName))
    {
        return Results.BadRequest(new { error = $"File format '{Path.GetExtension(file.FileName)}' is not supported for compression." });
    }

    string ext = Path.GetExtension(file.FileName);
    string tempInput = TempFileManager.CreateTempFilePath(ext);
    string tempOutput = TempFileManager.CreateTempFilePath(ext);

    try
    {
        await using (var stream = File.Create(tempInput))
        {
            await file.CopyToAsync(stream, ct);
        }

        var options = new CompressionOptions
        {
            CompressionRatio = Math.Clamp(ratio ?? 1, 1, 100),
            StripMetadata = stripMetadata ?? true,
            HardwareAcceleration = (useGpu ?? true) ? VideoHardwareAcceleration.Auto : VideoHardwareAcceleration.CpuOnly,
            VideoCodec = string.Equals(videoCodec, "H265", StringComparison.OrdinalIgnoreCase) ? VideoCodec.H265 : VideoCodec.H264
        };

        var result = await compressionService.CompressAsync(tempInput, tempOutput, options, cancellationToken: ct);

        string downloadName = $"{Path.GetFileNameWithoutExtension(file.FileName)}_compressed{ext}";
        return CreateFileResponse([(tempOutput, downloadName)], destinationDir, $"{downloadName}.zip");
    }
    finally
    {
        TempFileManager.SafeDelete(tempInput);
        TempFileManager.SafeDelete(tempOutput);
    }
}).DisableAntiforgery();

// Batch file compression endpoint
app.MapPost("/api/compress/batch", async (
    [FromForm] IFormFileCollection? files,
    [FromForm] int? ratio,
    [FromForm] bool? stripMetadata,
    [FromForm] bool? useGpu,
    [FromForm] string? videoCodec,
    [FromForm] string? destinationDir,
    [FromServices] IFileCompressionService compressionService,
    CancellationToken ct) =>
{
    if (files == null || files.Count == 0)
    {
        return Results.BadRequest(new { error = "No files uploaded." });
    }

    var options = new CompressionOptions
    {
        CompressionRatio = Math.Clamp(ratio ?? 1, 1, 100),
        StripMetadata = stripMetadata ?? true,
        HardwareAcceleration = (useGpu ?? true) ? VideoHardwareAcceleration.Auto : VideoHardwareAcceleration.CpuOnly,
        VideoCodec = string.Equals(videoCodec, "H265", StringComparison.OrdinalIgnoreCase) ? VideoCodec.H265 : VideoCodec.H264
    };

    List<(string TempInput, string TempOutput, string FileName)> tempInputs = [with(files.Count)];

    try
    {
        foreach (var file in files)
        {
            if (!compressionService.CanCompress(file.FileName)) continue;

            string ext = Path.GetExtension(file.FileName);
            string tempIn = TempFileManager.CreateTempFilePath(ext);
            string tempOut = TempFileManager.CreateTempFilePath(ext);

            await using (var stream = File.Create(tempIn))
            {
                await file.CopyToAsync(stream, ct);
            }

            tempInputs.Add((tempIn, tempOut, file.FileName));
        }

        if (tempInputs.Count == 0)
        {
            return Results.BadRequest(new { error = "None of the uploaded files are supported for compression." });
        }

        List<(string FilePath, string EntryName)> compressedItems = [with(tempInputs.Count)];
        foreach (var (tempIn, tempOut, originalName) in tempInputs)
        {
            await compressionService.CompressAsync(tempIn, tempOut, options, cancellationToken: ct);
            string ext = Path.GetExtension(originalName);
            string entryName = $"{Path.GetFileNameWithoutExtension(originalName)}_compressed{ext}";
            compressedItems.Add((tempOut, entryName));
        }

        return CreateFileResponse(compressedItems, destinationDir, "compressed_files.zip");
    }
    finally
    {
        foreach (var (tempIn, tempOut, _) in tempInputs)
        {
            TempFileManager.SafeDelete(tempIn);
            TempFileManager.SafeDelete(tempOut);
        }
    }
}).DisableAntiforgery();

// Single image format conversion endpoint
app.MapPost("/api/convert", async (
    [FromForm] IFormFile? file,
    [FromForm] string? targetFormat,
    [FromForm] string? destinationDir,
    [FromServices] IImageService imageService,
    CancellationToken ct) =>
{
    if (file == null || file.Length == 0)
    {
        return Results.BadRequest(new { error = "No file uploaded." });
    }

    if (string.IsNullOrWhiteSpace(targetFormat) || !Enum.TryParse<MagickFormat>(targetFormat, true, out var format))
    {
        return Results.BadRequest(new { error = $"Target format '{targetFormat}' is invalid." });
    }

    string ext = Path.GetExtension(file.FileName);
    if (!imageService.SupportedExtensions.Contains(ext))
    {
        return Results.BadRequest(new { error = $"Image format '{ext}' is not supported." });
    }

    string tempInput = TempFileManager.CreateTempFilePath(ext);
    string tempDir = Path.Combine(TempFileManager.GetTempDirectory(), $"img_dir_{Guid.NewGuid():N}");
    Directory.CreateDirectory(tempDir);

    try
    {
        await using (var stream = File.Create(tempInput))
        {
            await file.CopyToAsync(stream, ct);
        }

        await imageService.ConvertBatchAsync(
            [tempInput],
            tempDir,
            format,
            cancellationToken: ct);

        var convertedFiles = Directory.GetFiles(tempDir);
        if (convertedFiles.Length == 0)
        {
            return Results.Problem("Conversion yielded no output file.");
        }

        string outputFile = convertedFiles[0];
        string downloadName = Path.GetFileName(outputFile);

        return CreateFileResponse([(outputFile, downloadName)], destinationDir, $"{downloadName}.zip");
    }
    finally
    {
        TempFileManager.SafeDelete(tempInput);
        if (Directory.Exists(tempDir))
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }
}).DisableAntiforgery();

// Batch image format conversion endpoint
app.MapPost("/api/convert/batch", async (
    [FromForm] IFormFileCollection? files,
    [FromForm] string? targetFormat,
    [FromForm] string? destinationDir,
    [FromServices] IImageService imageService,
    CancellationToken ct) =>
{
    if (files == null || files.Count == 0)
    {
        return Results.BadRequest(new { error = "No files uploaded." });
    }

    if (string.IsNullOrWhiteSpace(targetFormat) || !Enum.TryParse<MagickFormat>(targetFormat, true, out var format))
    {
        return Results.BadRequest(new { error = $"Target format '{targetFormat}' is invalid." });
    }

    List<string> tempInputs = [with(files.Count)];
    string tempDir = Path.Combine(TempFileManager.GetTempDirectory(), $"img_batch_{Guid.NewGuid():N}");
    Directory.CreateDirectory(tempDir);

    try
    {
        foreach (var file in files)
        {
            string ext = Path.GetExtension(file.FileName);
            if (!imageService.SupportedExtensions.Contains(ext)) continue;

            string tempIn = TempFileManager.CreateTempFilePath(ext);
            await using (var stream = File.Create(tempIn))
            {
                await file.CopyToAsync(stream, ct);
            }
            tempInputs.Add(tempIn);
        }

        if (tempInputs.Count == 0)
        {
            return Results.BadRequest(new { error = "None of the uploaded images are supported." });
        }

        await imageService.ConvertBatchAsync(tempInputs, tempDir, format, cancellationToken: ct);

        var convertedFiles = Directory.GetFiles(tempDir);
        if (convertedFiles.Length == 0)
        {
            return Results.Problem("Conversion yielded no output files.");
        }

        var items = convertedFiles.Select(f => (f, Path.GetFileName(f))).ToList();
        return CreateFileResponse(items, destinationDir, "converted_images.zip");
    }
    finally
    {
        foreach (var f in tempInputs) TempFileManager.SafeDelete(f);
        if (Directory.Exists(tempDir))
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }
}).DisableAntiforgery();

// PDF merge endpoint
app.MapPost("/api/pdf/merge", async (
    [FromForm] IFormFileCollection? files,
    [FromForm] string? destinationDir,
    [FromServices] IPdfService pdfService,
    CancellationToken ct) =>
{
    if (files == null || files.Count < 2)
    {
        return Results.BadRequest(new { error = "At least two PDF files are required for merging." });
    }

    List<string> tempInputs = [with(files.Count)];
    string tempOutput = TempFileManager.CreateTempFilePath(".pdf");

    try
    {
        foreach (var file in files)
        {
            string tempInput = TempFileManager.CreateTempFilePath(".pdf");
            await using (var stream = File.Create(tempInput))
            {
                await file.CopyToAsync(stream, ct);
            }
            tempInputs.Add(tempInput);
        }

        await pdfService.MergeAsync(tempInputs, tempOutput, ct);

        return CreateFileResponse([(tempOutput, "merged_document.pdf")], destinationDir, "merged_document.zip", "application/pdf");
    }
    finally
    {
        foreach (var f in tempInputs) TempFileManager.SafeDelete(f);
        TempFileManager.SafeDelete(tempOutput);
    }
}).DisableAntiforgery();

// PDF extract endpoint
app.MapPost("/api/pdf/extract", async (
    [FromForm] IFormFile? file,
    [FromForm] string? pageRange,
    [FromForm] string? destinationDir,
    [FromServices] IPdfService pdfService,
    CancellationToken ct) =>
{
    if (file == null || file.Length == 0)
    {
        return Results.BadRequest(new { error = "No PDF file uploaded." });
    }

    if (string.IsNullOrWhiteSpace(pageRange))
    {
        return Results.BadRequest(new { error = "Page range must be specified (e.g. '1-3, 5')." });
    }

    string tempInput = TempFileManager.CreateTempFilePath(".pdf");
    string tempOutput = TempFileManager.CreateTempFilePath(".pdf");

    try
    {
        await using (var stream = File.Create(tempInput))
        {
            await file.CopyToAsync(stream, ct);
        }

        await pdfService.ExtractPagesAsync(tempInput, tempOutput, pageRange, ct);

        string downloadName = $"{Path.GetFileNameWithoutExtension(file.FileName)}_extracted.pdf";
        return CreateFileResponse([(tempOutput, downloadName)], destinationDir, $"{downloadName}.zip", "application/pdf");
    }
    finally
    {
        TempFileManager.SafeDelete(tempInput);
        TempFileManager.SafeDelete(tempOutput);
    }
}).DisableAntiforgery();

// PDF insert blank page endpoint
app.MapPost("/api/pdf/insert", async (
    [FromForm] IFormFile? file,
    [FromForm] int? afterPage,
    [FromForm] string? destinationDir,
    [FromServices] IPdfService pdfService,
    CancellationToken ct) =>
{
    if (file == null || file.Length == 0)
    {
        return Results.BadRequest(new { error = "No PDF file uploaded." });
    }

    if (afterPage == null || afterPage < 0)
    {
        return Results.BadRequest(new { error = "Page number must be 0 or greater." });
    }

    string tempInput = TempFileManager.CreateTempFilePath(".pdf");
    string tempOutput = TempFileManager.CreateTempFilePath(".pdf");

    try
    {
        await using (var stream = File.Create(tempInput))
        {
            await file.CopyToAsync(stream, ct);
        }

        await pdfService.InsertBlankPageAsync(tempInput, tempOutput, afterPage.Value, ct);

        string downloadName = $"{Path.GetFileNameWithoutExtension(file.FileName)}_modified.pdf";
        return CreateFileResponse([(tempOutput, downloadName)], destinationDir, $"{downloadName}.zip", "application/pdf");
    }
    finally
    {
        TempFileManager.SafeDelete(tempInput);
        TempFileManager.SafeDelete(tempOutput);
    }
}).DisableAntiforgery();

// PDF rotate endpoint
app.MapPost("/api/pdf/rotate", async (
    [FromForm] IFormFile? file,
    [FromForm] int? angle,
    [FromForm] string? pageRange,
    [FromForm] string? destinationDir,
    [FromServices] IPdfService pdfService,
    CancellationToken ct) =>
{
    if (file == null || file.Length == 0)
    {
        return Results.BadRequest(new { error = "No PDF file uploaded." });
    }

    if (angle is not (90 or 180 or 270))
    {
        return Results.BadRequest(new { error = "Rotation angle must be 90, 180, or 270." });
    }

    string tempInput = TempFileManager.CreateTempFilePath(".pdf");
    string tempOutput = TempFileManager.CreateTempFilePath(".pdf");

    try
    {
        await using (var stream = File.Create(tempInput))
        {
            await file.CopyToAsync(stream, ct);
        }

        await pdfService.RotatePagesAsync(tempInput, tempOutput, (PdfRotationAngle)angle.Value, pageRange ?? "all", ct);

        string downloadName = $"{Path.GetFileNameWithoutExtension(file.FileName)}_rotated.pdf";
        return CreateFileResponse([(tempOutput, downloadName)], destinationDir, $"{downloadName}.zip", "application/pdf");
    }
    finally
    {
        TempFileManager.SafeDelete(tempInput);
        TempFileManager.SafeDelete(tempOutput);
    }
}).DisableAntiforgery();

// PDF encrypt endpoint
app.MapPost("/api/pdf/encrypt", async (
    [FromForm] IFormFileCollection? files,
    [FromForm] string? password,
    [FromForm] string? destinationDir,
    [FromServices] IPdfService pdfService,
    CancellationToken ct) =>
{
    if (files == null || files.Count == 0)
    {
        return Results.BadRequest(new { error = "No PDF files uploaded." });
    }

    if (string.IsNullOrEmpty(password))
    {
        return Results.BadRequest(new { error = "Password cannot be empty." });
    }

    List<(string InPath, string OutPath, string OriginalName)> tempFiles = [with(files.Count)];

    try
    {
        foreach (var file in files)
        {
            if (!file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) continue;

            string tempIn = TempFileManager.CreateTempFilePath(".pdf");
            string tempOut = TempFileManager.CreateTempFilePath(".pdf");

            await using (var stream = File.Create(tempIn))
            {
                await file.CopyToAsync(stream, ct);
            }

            tempFiles.Add((tempIn, tempOut, file.FileName));
        }

        if (tempFiles.Count == 0)
        {
            return Results.BadRequest(new { error = "No valid PDF documents uploaded." });
        }

        foreach (var (inPath, outPath, _) in tempFiles)
        {
            await pdfService.EncryptAsync(inPath, outPath, password, ct);
        }

        var items = tempFiles
            .Select(t => (t.OutPath, $"{Path.GetFileNameWithoutExtension(t.OriginalName)}_encrypted.pdf"))
            .ToList();

        return CreateFileResponse(items, destinationDir, "encrypted_pdfs.zip", "application/pdf");
    }
    finally
    {
        foreach (var (inPath, outPath, _) in tempFiles)
        {
            TempFileManager.SafeDelete(inPath);
            TempFileManager.SafeDelete(outPath);
        }
    }
}).DisableAntiforgery();

// PDF decrypt endpoint
app.MapPost("/api/pdf/decrypt", async (
    [FromForm] IFormFileCollection? files,
    [FromForm] string? password,
    [FromForm] string? destinationDir,
    [FromServices] IPdfService pdfService,
    CancellationToken ct) =>
{
    if (files == null || files.Count == 0)
    {
        return Results.BadRequest(new { error = "No PDF files uploaded." });
    }

    if (string.IsNullOrEmpty(password))
    {
        return Results.BadRequest(new { error = "Password cannot be empty." });
    }

    List<(string InPath, string OutPath, string OriginalName)> tempFiles = [with(files.Count)];

    try
    {
        foreach (var file in files)
        {
            if (!file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) continue;

            string tempIn = TempFileManager.CreateTempFilePath(".pdf");
            string tempOut = TempFileManager.CreateTempFilePath(".pdf");

            await using (var stream = File.Create(tempIn))
            {
                await file.CopyToAsync(stream, ct);
            }

            tempFiles.Add((tempIn, tempOut, file.FileName));
        }

        if (tempFiles.Count == 0)
        {
            return Results.BadRequest(new { error = "No valid PDF documents uploaded." });
        }

        foreach (var (inPath, outPath, _) in tempFiles)
        {
            await pdfService.DecryptAsync(inPath, outPath, password, ct);
        }

        var items = tempFiles
            .Select(t => (t.OutPath, $"{Path.GetFileNameWithoutExtension(t.OriginalName)}_decrypted.pdf"))
            .ToList();

        return CreateFileResponse(items, destinationDir, "decrypted_pdfs.zip", "application/pdf");
    }
    finally
    {
        foreach (var (inPath, outPath, _) in tempFiles)
        {
            TempFileManager.SafeDelete(inPath);
            TempFileManager.SafeDelete(outPath);
        }
    }
}).DisableAntiforgery();

// PDF split endpoint
app.MapPost("/api/pdf/split", async (
    [FromForm] IFormFile? file,
    [FromForm] int? pagesPerSplit,
    [FromForm] string? destinationDir,
    [FromServices] IPdfService pdfService,
    CancellationToken ct) =>
{
    if (file == null || file.Length == 0)
    {
        return Results.BadRequest(new { error = "No PDF file uploaded." });
    }

    if (pagesPerSplit == null || pagesPerSplit < 1)
    {
        return Results.BadRequest(new { error = "pagesPerSplit must be 1 or greater." });
    }

    string tempInput = TempFileManager.CreateTempFilePath(".pdf");
    string splitTempDir = Path.Combine(TempFileManager.GetTempDirectory(), $"split_{Guid.NewGuid():N}");
    Directory.CreateDirectory(splitTempDir);

    try
    {
        await using (var stream = File.Create(tempInput))
        {
            await file.CopyToAsync(stream, ct);
        }

        var splitFiles = await pdfService.SplitPdfAsync(tempInput, splitTempDir, pagesPerSplit.Value, ct);
        var items = splitFiles.Select(f => (f, Path.GetFileName(f))).ToList();
        string baseName = Path.GetFileNameWithoutExtension(file.FileName);

        return CreateFileResponse(items, destinationDir, $"{baseName}_split.zip", "application/pdf");
    }
    finally
    {
        TempFileManager.SafeDelete(tempInput);
        if (Directory.Exists(splitTempDir))
        {
            try { Directory.Delete(splitTempDir, true); } catch { }
        }
    }
}).DisableAntiforgery();

// PDF to images conversion endpoint
app.MapPost("/api/pdf/to-images", async (
    [FromForm] IFormFile? file,
    [FromForm] string? targetFormat,
    [FromForm] int? dpi,
    [FromForm] string? destinationDir,
    [FromServices] IPdfService pdfService,
    CancellationToken ct) =>
{
    if (file == null || file.Length == 0)
    {
        return Results.BadRequest(new { error = "No PDF file uploaded." });
    }

    MagickFormat format = MagickFormat.Png;
    if (!string.IsNullOrWhiteSpace(targetFormat))
    {
        if (targetFormat.Equals("jpg", StringComparison.OrdinalIgnoreCase) || targetFormat.Equals("jpeg", StringComparison.OrdinalIgnoreCase))
        {
            format = MagickFormat.Jpg;
        }
        else if (targetFormat.Equals("webp", StringComparison.OrdinalIgnoreCase))
        {
            format = MagickFormat.WebP;
        }
        else if (!targetFormat.Equals("png", StringComparison.OrdinalIgnoreCase))
        {
            return Results.BadRequest(new { error = $"Target format '{targetFormat}' is not supported. Use png, jpg, or webp." });
        }
    }

    int resolvedDpi = Math.Clamp(dpi ?? 150, 72, 600);
    string tempInput = TempFileManager.CreateTempFilePath(".pdf");
    string imagesTempDir = Path.Combine(TempFileManager.GetTempDirectory(), $"pdf_imgs_{Guid.NewGuid():N}");
    Directory.CreateDirectory(imagesTempDir);

    try
    {
        await using (var stream = File.Create(tempInput))
        {
            await file.CopyToAsync(stream, ct);
        }

        var images = await pdfService.ConvertPdfToImagesAsync(tempInput, imagesTempDir, format, resolvedDpi, ct);
        var items = images.Select(f => (f, Path.GetFileName(f))).ToList();
        string baseName = Path.GetFileNameWithoutExtension(file.FileName);

        string mime = format switch
        {
            MagickFormat.Jpg => "image/jpeg",
            MagickFormat.WebP => "image/webp",
            _ => "image/png"
        };

        return CreateFileResponse(items, destinationDir, $"{baseName}_images.zip", mime);
    }
    finally
    {
        TempFileManager.SafeDelete(tempInput);
        if (Directory.Exists(imagesTempDir))
        {
            try { Directory.Delete(imagesTempDir, true); } catch { }
        }
    }
}).DisableAntiforgery();

// Images to PDF conversion endpoint
app.MapPost("/api/pdf/images-to-pdf", async (
    [FromForm] IFormFileCollection? files,
    [FromForm] string? destinationDir,
    [FromServices] IPdfService pdfService,
    CancellationToken ct) =>
{
    if (files == null || files.Count == 0)
    {
        return Results.BadRequest(new { error = "At least one image file is required." });
    }

    List<string> tempInputs = [with(files.Count)];
    string tempOutput = TempFileManager.CreateTempFilePath(".pdf");

    try
    {
        foreach (var file in files)
        {
            string ext = Path.GetExtension(file.FileName);
            string tempIn = TempFileManager.CreateTempFilePath(ext);
            await using (var stream = File.Create(tempIn))
            {
                await file.CopyToAsync(stream, ct);
            }
            tempInputs.Add(tempIn);
        }

        await pdfService.ConvertImagesToPdfAsync(tempInputs, tempOutput, ct);

        return CreateFileResponse([(tempOutput, "images_converted.pdf")], destinationDir, "images_converted.zip", "application/pdf");
    }
    finally
    {
        foreach (var f in tempInputs) TempFileManager.SafeDelete(f);
        TempFileManager.SafeDelete(tempOutput);
    }
}).DisableAntiforgery();

// Fallback: serve React SPA index.html, or developer friendly message if not yet compiled
app.MapFallback(async context =>
{
    string indexPath = Path.Combine(app.Environment.WebRootPath ?? Path.Combine(AppContext.BaseDirectory, "wwwroot"), "index.html");
    if (File.Exists(indexPath))
    {
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.SendFileAsync(indexPath);
    }
    else
    {
        context.Response.StatusCode = 200;
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync("""
            <!DOCTYPE html>
            <html lang="en">
            <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <title>QuickTools Web Service</title>
                <style>
                    body { font-family: system-ui, -apple-system, sans-serif; background: #121212; color: #f5f5f5; padding: 40px; text-align: center; }
                    .card { max-width: 500px; margin: 40px auto; background: #1d1d1d; border: 1px solid #2d2d30; border-radius: 8px; padding: 24px; text-align: left; }
                    code { background: #222; color: #00adb5; padding: 3px 6px; border-radius: 4px; font-size: 0.9em; }
                    h1 { color: #00adb5; margin-bottom: 8px; }
                </style>
            </head>
            <body>
                <h1>⚡ QuickTools Web Service</h1>
                <p>Minimal API is running successfully on .NET 11.</p>
                <div class="card">
                    <h3>Frontend Build Notice</h3>
                    <p>The React web client has not been built yet.</p>
                    <p>To compile and serve the web UI:</p>
                    <p><code>cd src/QuickTools.Web/client && pnpm install && pnpm run build</code></p>
                </div>
            </body>
            </html>
            """);
    }
});

app.Run();

/// <summary>
/// Background janitor running periodically to purge orphaned temporary upload files.
/// </summary>
public class TempFileJanitorService : BackgroundService
{
    private readonly ILogger<TempFileJanitorService> _logger;

    public TempFileJanitorService(ILogger<TempFileJanitorService> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(10));
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                TempFileManager.CleanupOrphanedFiles(TimeSpan.FromMinutes(10));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to clean orphaned temp files.");
            }
        }
    }
}

public static class EndpointResponseHelper
{
    public static IResult CreateFileResponse(
        IReadOnlyList<(string FilePath, string FileName)> items,
        string? destinationDir,
        string zipName,
        string singleContentType = "application/octet-stream")
    {
        if (items.Count == 0)
        {
            return Results.Problem("No output files generated.");
        }

        if (!string.IsNullOrWhiteSpace(destinationDir))
        {
            try
            {
                Directory.CreateDirectory(destinationDir);
                List<string> saved = [with(items.Count)];
                foreach (var (filePath, fileName) in items)
                {
                    string safeFileName = Path.GetFileName(fileName);
                    string dest = Path.Combine(destinationDir, safeFileName);
                    File.Copy(filePath, dest, overwrite: true);
                    saved.Add(dest);
                }
                return Results.Ok(new
                {
                    success = true,
                    savedDirectly = true,
                    destinationDir,
                    fileCount = saved.Count,
                    files = saved
                });
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { error = $"Failed to save directly to '{destinationDir}': {ex.Message}" });
            }
        }

        if (items.Count == 1)
        {
            byte[] bytes = File.ReadAllBytes(items[0].FilePath);
            return Results.File(bytes, singleContentType, items[0].FileName);
        }

        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (filePath, fileName) in items)
            {
                archive.CreateEntryFromFile(filePath, fileName, CompressionLevel.Optimal);
            }
        }
        return Results.File(memoryStream.ToArray(), "application/zip", zipName);
    }
}

// Enable WebApplicationFactory referencing for integration test projects
public partial class Program { }

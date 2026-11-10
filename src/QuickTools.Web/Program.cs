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
    version = "1.0.0",
    framework = ".NET 10",
    ffmpegAvailable = videoService.IsAvailable(),
    timestamp = DateTime.UtcNow
}));

// Single file compression endpoint
app.MapPost("/api/compress", async (
    [FromForm] IFormFile? file,
    [FromForm] int? ratio,
    [FromForm] bool? stripMetadata,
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
            StripMetadata = stripMetadata ?? true
        };

        var result = await compressionService.CompressAsync(tempInput, tempOutput, options, cancellationToken: ct);

        byte[] outputBytes = await File.ReadAllBytesAsync(tempOutput, ct);
        string downloadName = $"{Path.GetFileNameWithoutExtension(file.FileName)}_compressed{ext}";

        return Results.File(
            outputBytes,
            "application/octet-stream",
            downloadName,
            enableRangeProcessing: false);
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
        StripMetadata = stripMetadata ?? true
    };

    var tempInputs = new List<(string TempInput, string TempOutput, string FileName)>();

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

        var compressedItems = new List<(string FilePath, string EntryName)>();
        foreach (var (tempIn, tempOut, originalName) in tempInputs)
        {
            await compressionService.CompressAsync(tempIn, tempOut, options, cancellationToken: ct);
            string ext = Path.GetExtension(originalName);
            string entryName = $"{Path.GetFileNameWithoutExtension(originalName)}_compressed{ext}";
            compressedItems.Add((tempOut, entryName));
        }

        if (compressedItems.Count == 1)
        {
            byte[] singleBytes = await File.ReadAllBytesAsync(compressedItems[0].FilePath, ct);
            return Results.File(singleBytes, "application/octet-stream", compressedItems[0].EntryName);
        }

        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (filePath, entryName) in compressedItems)
            {
                archive.CreateEntryFromFile(filePath, entryName, CompressionLevel.Optimal);
            }
        }
        memoryStream.Position = 0;
        return Results.File(memoryStream.ToArray(), "application/zip", "compressed_files.zip");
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
            new[] { tempInput },
            tempDir,
            format,
            cancellationToken: ct);

        var convertedFiles = Directory.GetFiles(tempDir);
        if (convertedFiles.Length == 0)
        {
            return Results.Problem("Conversion yielded no output file.");
        }

        string outputFile = convertedFiles[0];
        byte[] outputBytes = await File.ReadAllBytesAsync(outputFile, ct);
        string downloadName = Path.GetFileName(outputFile);

        return Results.File(outputBytes, "application/octet-stream", downloadName);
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

    var tempInputs = new List<string>();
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

        if (convertedFiles.Length == 1)
        {
            byte[] singleBytes = await File.ReadAllBytesAsync(convertedFiles[0], ct);
            return Results.File(singleBytes, "application/octet-stream", Path.GetFileName(convertedFiles[0]));
        }

        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in convertedFiles)
            {
                archive.CreateEntryFromFile(file, Path.GetFileName(file), CompressionLevel.Optimal);
            }
        }
        memoryStream.Position = 0;
        return Results.File(memoryStream.ToArray(), "application/zip", "converted_images.zip");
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
    [FromServices] IPdfService pdfService,
    CancellationToken ct) =>
{
    if (files == null || files.Count < 2)
    {
        return Results.BadRequest(new { error = "At least two PDF files are required for merging." });
    }

    var tempInputs = new List<string>();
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

        byte[] outputBytes = await File.ReadAllBytesAsync(tempOutput, ct);
        return Results.File(outputBytes, "application/pdf", "merged_document.pdf");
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

        byte[] outputBytes = await File.ReadAllBytesAsync(tempOutput, ct);
        return Results.File(outputBytes, "application/pdf", $"{Path.GetFileNameWithoutExtension(file.FileName)}_extracted.pdf");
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

        byte[] outputBytes = await File.ReadAllBytesAsync(tempOutput, ct);
        return Results.File(outputBytes, "application/pdf", $"{Path.GetFileNameWithoutExtension(file.FileName)}_modified.pdf");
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

        byte[] outputBytes = await File.ReadAllBytesAsync(tempOutput, ct);
        return Results.File(outputBytes, "application/pdf", $"{Path.GetFileNameWithoutExtension(file.FileName)}_rotated.pdf");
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

    var tempFiles = new List<(string InPath, string OutPath, string OriginalName)>();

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

        if (tempFiles.Count == 1)
        {
            byte[] singleBytes = await File.ReadAllBytesAsync(tempFiles[0].OutPath, ct);
            string name = $"{Path.GetFileNameWithoutExtension(tempFiles[0].OriginalName)}_encrypted.pdf";
            return Results.File(singleBytes, "application/pdf", name);
        }

        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (_, outPath, originalName) in tempFiles)
            {
                string entryName = $"{Path.GetFileNameWithoutExtension(originalName)}_encrypted.pdf";
                archive.CreateEntryFromFile(outPath, entryName, CompressionLevel.Optimal);
            }
        }
        memoryStream.Position = 0;
        return Results.File(memoryStream.ToArray(), "application/zip", "encrypted_pdfs.zip");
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

// Images to PDF conversion endpoint
app.MapPost("/api/pdf/images-to-pdf", async (
    [FromForm] IFormFileCollection? files,
    [FromServices] IPdfService pdfService,
    CancellationToken ct) =>
{
    if (files == null || files.Count == 0)
    {
        return Results.BadRequest(new { error = "At least one image file is required." });
    }

    var tempInputs = new List<string>();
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

        byte[] outputBytes = await File.ReadAllBytesAsync(tempOutput, ct);
        return Results.File(outputBytes, "application/pdf", "images_converted.pdf");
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
                <p>Minimal API is running successfully on .NET 10.</p>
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

// Enable WebApplicationFactory referencing for integration test projects
public partial class Program { }

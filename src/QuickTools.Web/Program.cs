using System.Globalization;
using ImageMagick;
using Microsoft.AspNetCore.Mvc;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Extensions;
using QuickTools.Core.Models;

var builder = WebApplication.CreateBuilder(args);

// Register QuickTools Core engines
builder.Services.AddQuickToolsCore();

// Configure CORS for local development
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

app.UseCors("AllowAll");
app.UseDefaultFiles();
app.UseStaticFiles();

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

// File compression endpoint
app.MapPost("/api/compress", async (
    [FromForm] IFormFile file,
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
    string tempInput = Path.Combine(Path.GetTempPath(), $"upload_in_{Guid.NewGuid():N}{ext}");
    string tempOutput = Path.Combine(Path.GetTempPath(), $"upload_out_{Guid.NewGuid():N}{ext}");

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
        if (File.Exists(tempInput)) try { File.Delete(tempInput); } catch { }
        if (File.Exists(tempOutput)) try { File.Delete(tempOutput); } catch { }
    }
}).DisableAntiforgery();

// Image format conversion endpoint
app.MapPost("/api/convert", async (
    [FromForm] IFormFile file,
    [FromForm] string targetFormat,
    [FromServices] IImageService imageService,
    CancellationToken ct) =>
{
    if (file == null || file.Length == 0)
    {
        return Results.BadRequest(new { error = "No file uploaded." });
    }

    string ext = Path.GetExtension(file.FileName);
    if (!imageService.SupportedExtensions.Contains(ext))
    {
        return Results.BadRequest(new { error = $"Image format '{ext}' is not supported." });
    }

    if (!Enum.TryParse<MagickFormat>(targetFormat, true, out var format))
    {
        return Results.BadRequest(new { error = $"Target format '{targetFormat}' is invalid." });
    }

    string tempInput = Path.Combine(Path.GetTempPath(), $"upload_img_in_{Guid.NewGuid():N}{ext}");
    string tempDir = Path.Combine(Path.GetTempPath(), $"upload_img_dir_{Guid.NewGuid():N}");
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
        if (File.Exists(tempInput)) try { File.Delete(tempInput); } catch { }
        if (Directory.Exists(tempDir)) try { Directory.Delete(tempDir, true); } catch { }
    }
}).DisableAntiforgery();

// PDF merge endpoint
app.MapPost("/api/pdf/merge", async (
    [FromForm] IFormFileCollection files,
    [FromServices] IPdfService pdfService,
    CancellationToken ct) =>
{
    if (files.Count < 2)
    {
        return Results.BadRequest(new { error = "At least two PDF files are required for merging." });
    }

    var tempInputs = new List<string>();
    string tempOutput = Path.Combine(Path.GetTempPath(), $"merged_{Guid.NewGuid():N}.pdf");

    try
    {
        foreach (var file in files)
        {
            string tempInput = Path.Combine(Path.GetTempPath(), $"merge_in_{Guid.NewGuid():N}.pdf");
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
        foreach (var f in tempInputs) if (File.Exists(f)) try { File.Delete(f); } catch { }
        if (File.Exists(tempOutput)) try { File.Delete(tempOutput); } catch { }
    }
}).DisableAntiforgery();

// PDF extract endpoint
app.MapPost("/api/pdf/extract", async (
    [FromForm] IFormFile file,
    [FromForm] string pageRange,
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

    string tempInput = Path.Combine(Path.GetTempPath(), $"extract_in_{Guid.NewGuid():N}.pdf");
    string tempOutput = Path.Combine(Path.GetTempPath(), $"extract_out_{Guid.NewGuid():N}.pdf");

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
        if (File.Exists(tempInput)) try { File.Delete(tempInput); } catch { }
        if (File.Exists(tempOutput)) try { File.Delete(tempOutput); } catch { }
    }
}).DisableAntiforgery();

// PDF rotate endpoint
app.MapPost("/api/pdf/rotate", async (
    [FromForm] IFormFile file,
    [FromForm] int angle,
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

    string tempInput = Path.Combine(Path.GetTempPath(), $"rotate_in_{Guid.NewGuid():N}.pdf");
    string tempOutput = Path.Combine(Path.GetTempPath(), $"rotate_out_{Guid.NewGuid():N}.pdf");

    try
    {
        await using (var stream = File.Create(tempInput))
        {
            await file.CopyToAsync(stream, ct);
        }

        await pdfService.RotatePagesAsync(tempInput, tempOutput, (PdfRotationAngle)angle, pageRange ?? "all", ct);

        byte[] outputBytes = await File.ReadAllBytesAsync(tempOutput, ct);
        return Results.File(outputBytes, "application/pdf", $"{Path.GetFileNameWithoutExtension(file.FileName)}_rotated.pdf");
    }
    finally
    {
        if (File.Exists(tempInput)) try { File.Delete(tempInput); } catch { }
        if (File.Exists(tempOutput)) try { File.Delete(tempOutput); } catch { }
    }
}).DisableAntiforgery();

// Fallback route for SPA
app.MapFallbackToFile("index.html");

app.Run();


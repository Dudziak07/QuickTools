using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ImageMagick;
using Spectre.Console;

namespace ImageConverter;

internal class Program
{
    public static async Task Main(string[] args)
    {
        var ui = new UiConsoleHandler();
        await ui.RunAsync();
    }
}

/// <summary>
/// Orchestrates the interactive CLI user interface, options collection, and progress reporting.
/// </summary>
internal class UiConsoleHandler
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".heic", ".bmp", ".tiff", ".tif"
    };

    private readonly ConcurrentDictionary<string, int> _fileToSlotMap = new();
    private readonly ConcurrentBag<(string FilePath, string ErrorMessage)> _errors = new();
    private readonly object _slotLock = new();

    public async Task RunAsync()
    {
        while (true)
        {
            AnsiConsole.Clear();
            AnsiConsole.Write(new FigletText("Image Converter").Centered().Color(Color.Aqua));
            AnsiConsole.Write(new Rule("[yellow]NET 10.0 Native AOT High-Performance Image Converter[/]").Centered());
            AnsiConsole.WriteLine();

            var choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Choose an option:")
                    .PageSize(5)
                    .AddChoices("Convert individual files", "Convert entire directory", "Exit"));

            if (choice == "Exit")
            {
                AnsiConsole.MarkupLine("[green]Thank you for using Image Converter. Goodbye![/]");
                break;
            }

            List<string> filesToProcess = new();
            string? sourceDir = null;

            if (choice == "Convert individual files")
            {
                var input = AnsiConsole.Prompt(
                    new TextPrompt<string>("Enter image file paths (comma-separated):")
                        .Validate(input =>
                        {
                            if (string.IsNullOrWhiteSpace(input))
                                return ValidationResult.Error("[red]Paths cannot be empty.[/]");

                            var paths = input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                            if (paths.Length == 0)
                                return ValidationResult.Error("[red]Please enter at least one valid path.[/]");

                            foreach (var path in paths)
                            {
                                if (!File.Exists(path))
                                    return ValidationResult.Error($"[red]File not found: {path}[/]");

                                var ext = Path.GetExtension(path);
                                if (!SupportedExtensions.Contains(ext))
                                    return ValidationResult.Error($"[red]Unsupported file format: {ext} for file '{path}'. Supported formats: JPG, PNG, WebP, HEIC, BMP, TIFF[/]");
                            }
                            return ValidationResult.Success();
                        }));

                filesToProcess = input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                if (filesToProcess.Count > 0)
                {
                    sourceDir = Path.GetDirectoryName(filesToProcess[0]);
                }
            }
            else if (choice == "Convert entire directory")
            {
                sourceDir = AnsiConsole.Prompt(
                    new TextPrompt<string>("Enter the source directory path:")
                        .Validate(path =>
                        {
                            if (string.IsNullOrWhiteSpace(path))
                                return ValidationResult.Error("[red]Path cannot be empty.[/]");
                            if (!Directory.Exists(path))
                                return ValidationResult.Error("[red]Directory does not exist.[/]");
                            return ValidationResult.Success();
                        }));

                filesToProcess = Directory.EnumerateFiles(sourceDir)
                    .Where(f => SupportedExtensions.Contains(Path.GetExtension(f)))
                    .ToList();

                if (filesToProcess.Count == 0)
                {
                    AnsiConsole.MarkupLine("[yellow]No supported image files found in the directory.[/]");
                    AnsiConsole.WriteLine("Press Enter to return to main menu...");
                    Console.ReadLine();
                    continue;
                }
            }

            var formatName = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Select target image format:")
                    .AddChoices("JPG", "PNG", "WebP", "HEIC", "BMP"));

            var targetFormat = formatName switch
            {
                "JPG" => MagickFormat.Jpg,
                "PNG" => MagickFormat.Png,
                "WebP" => MagickFormat.WebP,
                "HEIC" => MagickFormat.Heic,
                "BMP" => MagickFormat.Bmp,
                _ => MagickFormat.Jpg
            };

            var destChoice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("Select destination directory:")
                    .AddChoices("Same as source directory", "Custom directory"));

            string destinationDir;
            if (destChoice == "Same as source directory")
            {
                destinationDir = sourceDir ?? Directory.GetCurrentDirectory();
            }
            else
            {
                destinationDir = AnsiConsole.Prompt(
                    new TextPrompt<string>("Enter the destination directory path:")
                        .Validate(path =>
                        {
                            if (string.IsNullOrWhiteSpace(path))
                                return ValidationResult.Error("[red]Path cannot be empty.[/]");
                            return ValidationResult.Success();
                        }));
            }

            // Run conversion
            await RunConversionProcessAsync(filesToProcess, destinationDir, targetFormat);

            AnsiConsole.WriteLine();
            AnsiConsole.MarkupLine("[green]Task completed.[/]");
            AnsiConsole.WriteLine("Press Enter to return to the main menu...");
            Console.ReadLine();
        }
    }

    private async Task RunConversionProcessAsync(List<string> files, string destinationDir, MagickFormat targetFormat)
    {
        _fileToSlotMap.Clear();
        _errors.Clear();

        int maxThreads = Environment.ProcessorCount;
        int totalFiles = files.Count;

        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine($"[blue]Starting conversion of {totalFiles} file(s) with up to {maxThreads} threads...[/]");
        AnsiConsole.WriteLine();

        var engine = new ConversionEngine(maxThreads);

        await AnsiConsole.Progress()
            .Columns(new ProgressColumn[]
            {
                new TaskDescriptionColumn(),
                new ProgressBarColumn(),
                new PercentageColumn(),
                new RemainingTimeColumn(),
                new SpinnerColumn(),
            })
            .StartAsync(async ctx =>
            {
                // Create Overall progress task
                var masterTask = ctx.AddTask("[green]Overall Progress[/]", maxValue: totalFiles);

                // Create the fixed worker slots
                int activeWorkers = Math.Min(maxThreads, totalFiles);
                var slots = new (ProgressTask Task, bool IsBusy)[activeWorkers];
                for (int i = 0; i < activeWorkers; i++)
                {
                    var task = ctx.AddTask($"Worker {i + 1}: [grey]idle[/]", autoStart: false, maxValue: 100);
                    slots[i] = (task, false);
                }

                // Callbacks defined inside progress context
                Func<string, Task> onFileStart = filePath =>
                {
                    int slotIndex;
                    lock (_slotLock)
                    {
                        slotIndex = Array.FindIndex(slots, s => !s.IsBusy);
                        if (slotIndex != -1)
                        {
                            slots[slotIndex] = (slots[slotIndex].Task, true);
                        }
                    }

                    if (slotIndex != -1)
                    {
                        _fileToSlotMap[filePath] = slotIndex;
                        var t = slots[slotIndex].Task;
                        t.Description = $"[yellow]Worker {slotIndex + 1}: {Path.GetFileName(filePath)}[/]";
                        t.Value = 0;
                        t.StartTask();
                    }

                    return Task.CompletedTask;
                };

                Action<string, int> onFileProgress = (filePath, percent) =>
                {
                    if (_fileToSlotMap.TryGetValue(filePath, out int slotIndex))
                    {
                        slots[slotIndex].Task.Value = percent;
                    }
                };

                Func<string, Task> onFileComplete = filePath =>
                {
                    if (_fileToSlotMap.TryRemove(filePath, out int slotIndex))
                    {
                        var t = slots[slotIndex].Task;
                        t.Value = 100;
                        t.StopTask();
                        lock (_slotLock)
                        {
                            slots[slotIndex] = (t, false);
                        }
                        t.Description = $"Worker {slotIndex + 1}: [grey]idle[/]";
                    }
                    masterTask.Increment(1);
                    return Task.CompletedTask;
                };

                Action<string, Exception> onFileError = (filePath, ex) =>
                {
                    if (_fileToSlotMap.TryRemove(filePath, out int slotIndex))
                    {
                        var t = slots[slotIndex].Task;
                        t.Value = 100;
                        t.StopTask();
                        lock (_slotLock)
                        {
                            slots[slotIndex] = (t, false);
                        }
                        t.Description = $"Worker {slotIndex + 1}: [red]failed[/]";
                    }
                    masterTask.Increment(1);
                    _errors.Add((filePath, ex.Message));
                };

                await engine.ConvertBatchAsync(
                    files,
                    destinationDir,
                    targetFormat,
                    onFileStart,
                    onFileProgress,
                    onFileComplete,
                    onFileError);
            });

        // Write conversion summary
        DisplaySummary(totalFiles);
    }

    private void DisplaySummary(int totalFiles)
    {
        int failed = _errors.Count;
        int successful = totalFiles - failed;

        var table = new Table().Border(TableBorder.Rounded);
        table.AddColumn("[bold]Result[/]");
        table.AddColumn("[bold]Count[/]");

        table.AddRow("[green]Successfully Converted[/]", successful.ToString());
        table.AddRow("[red]Failed[/]", failed.ToString());
        table.AddRow("[blue]Total Processed[/]", totalFiles.ToString());

        AnsiConsole.Write(table);

        if (failed > 0)
        {
            AnsiConsole.MarkupLine($"[red]Warning: {failed} error(s) occurred during conversion.[/]");
            AnsiConsole.MarkupLine("Error details have been saved to [yellow]converter_errors.log[/].");

            try
            {
                using var writer = new StreamWriter("converter_errors.log", append: true);
                writer.WriteLine($"--- Conversion Batch started at {DateTime.Now} ---");
                foreach (var err in _errors)
                {
                    writer.WriteLine($"File: {err.FilePath}");
                    writer.WriteLine($"Error: {err.ErrorMessage}");
                    writer.WriteLine();
                }
            }
            catch (Exception ex)
            {
                AnsiConsole.MarkupLine($"[red]Failed to write to converter_errors.log: {ex.Message}[/]");
            }
        }
    }
}

/// <summary>
/// A high-performance, multi-threaded image conversion engine.
/// </summary>
/// <param name="maxDegreeOfParallelism">The maximum number of concurrent file tasks.</param>
internal class ConversionEngine(int maxDegreeOfParallelism)
{
    private readonly int _maxDegreeOfParallelism = maxDegreeOfParallelism;

    /// <summary>
    /// Converts a batch of images to the target format in parallel.
    /// </summary>
    public async Task ConvertBatchAsync(
        IReadOnlyList<string> sourceFiles,
        string destinationDir,
        MagickFormat targetFormat,
        Func<string, Task>? onFileStart = null,
        Action<string, int>? onFileProgress = null,
        Func<string, Task>? onFileComplete = null,
        Action<string, Exception>? onFileError = null,
        CancellationToken cancellationToken = default)
    {
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = _maxDegreeOfParallelism,
            CancellationToken = cancellationToken
        };

        if (!Directory.Exists(destinationDir))
        {
            Directory.CreateDirectory(destinationDir);
        }

        await Parallel.ForEachAsync(sourceFiles, options, async (filePath, ct) =>
        {
            try
            {
                if (onFileStart is not null)
                {
                    await onFileStart(filePath);
                }

                using (var image = new MagickImage())
                {
                    // Read image asynchronously
                    await image.ReadAsync(filePath, ct);

                    // Subscribe to native progress callback
                    if (onFileProgress is not null)
                    {
                        image.Progress += (sender, e) =>
                        {
                            onFileProgress(filePath, (int)e.Progress);
                        };
                    }

                    string fileName = Path.GetFileNameWithoutExtension(filePath);
                    string extension = GetExtensionForFormat(targetFormat);
                    string destPath = Path.Combine(destinationDir, $"{fileName}.{extension}");

                    // Write output image asynchronously
                    await image.WriteAsync(destPath, targetFormat, ct);
                }

                if (onFileComplete is not null)
                {
                    await onFileComplete(filePath);
                }
            }
            catch (Exception ex)
            {
                onFileError?.Invoke(filePath, ex);
            }
        });
    }

    /// <summary>
    /// Gets the standard file extension for a given MagickFormat.
    /// </summary>
    private static string GetExtensionForFormat(MagickFormat format)
    {
        return format switch
        {
            MagickFormat.Jpg or MagickFormat.Jpeg => "jpg",
            MagickFormat.Png => "png",
            MagickFormat.WebP => "webp",
            MagickFormat.Heic => "heic",
            MagickFormat.Bmp => "bmp",
            MagickFormat.Tiff or MagickFormat.Tif => "tiff",
            _ => format.ToString().ToLowerInvariant()
        };
    }
}

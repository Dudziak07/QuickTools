using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Models;

namespace QuickTools.Core.Services;

/// <summary>
/// Video compression service implementation invoking external FFmpeg binary.
/// </summary>
public class VideoService : IVideoService
{
    private readonly ILogger<VideoService> _logger;
    private string? _cachedExecutablePath;

    private static readonly Regex DurationRegex = new(@"Duration:\s*(\d{2}):(\d{2}):(\d{2})\.(\d{2})", RegexOptions.Compiled);
    private static readonly Regex TimeRegex = new(@"time=\s*(\d{2}):(\d{2}):(\d{2})\.(\d{2})", RegexOptions.Compiled);

    public VideoService(ILogger<VideoService>? logger = null)
    {
        _logger = logger ?? NullLogger<VideoService>.Instance;
    }

    /// <inheritdoc />
    public bool IsAvailable()
    {
        string? path = GetExecutablePath();
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            return true;
        }

        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "ffmpeg",
                    Arguments = "-version",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            process.Start();
            process.WaitForExit(3000);
            return process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    /// <inheritdoc />
    public string? GetExecutablePath()
    {
        if (_cachedExecutablePath != null && File.Exists(_cachedExecutablePath))
        {
            return _cachedExecutablePath;
        }

        // 1. Check LocalApplicationData folder
        string appDataPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QuickTools", "bin", OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg");

        if (File.Exists(appDataPath))
        {
            _cachedExecutablePath = appDataPath;
            return appDataPath;
        }

        // 2. Check application directory
        string localPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg");
        if (File.Exists(localPath))
        {
            _cachedExecutablePath = localPath;
            return localPath;
        }

        // 3. Search system PATH
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (pathEnv != null)
        {
            string exeName = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
            foreach (var path in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                try
                {
                    string candidate = Path.Combine(path, exeName);
                    if (File.Exists(candidate))
                    {
                        _cachedExecutablePath = candidate;
                        return candidate;
                    }
                }
                catch { }
            }
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<CompressionResult> CompressVideoAsync(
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
            throw new FileNotFoundException("Source video file not found.", sourcePath);
        }

        string? ffmpegPath = GetExecutablePath();
        if (string.IsNullOrEmpty(ffmpegPath))
        {
            if (IsAvailable())
            {
                ffmpegPath = "ffmpeg";
            }
            else
            {
                throw new FileNotFoundException(
                    "FFmpeg executable was not found. Please ensure FFmpeg is installed in PATH or placed in '%LOCALAPPDATA%\\QuickTools\\bin\\ffmpeg.exe'.");
            }
        }

        long originalSize = new FileInfo(sourcePath).Length;
        string tempFile = Path.Combine(Path.GetTempPath(), $"quicktools_vid_{Guid.NewGuid():N}.mp4");

        try
        {
            int crf = 18 + (int)Math.Round((options.CompressionRatio - 1) * 33.0 / 99.0);
            string metadataArg = options.StripMetadata ? "-map_metadata -1" : string.Empty;
            string args = $"-i \"{sourcePath}\" -vcodec libx264 -crf {crf} -preset medium {metadataArg} -c:a aac -b:a 128k -y \"{tempFile}\"";

            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ffmpegPath,
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true
                }
            };

            TimeSpan totalDuration = TimeSpan.Zero;

            process.ErrorDataReceived += (_, e) =>
            {
                if (string.IsNullOrEmpty(e.Data)) return;

                if (totalDuration == TimeSpan.Zero)
                {
                    var durationMatch = DurationRegex.Match(e.Data);
                    if (durationMatch.Success &&
                        int.TryParse(durationMatch.Groups[1].Value, out int h) &&
                        int.TryParse(durationMatch.Groups[2].Value, out int m) &&
                        int.TryParse(durationMatch.Groups[3].Value, out int s) &&
                        int.TryParse(durationMatch.Groups[4].Value, out int ms))
                    {
                        totalDuration = new TimeSpan(0, h, m, s, ms * 10);
                    }
                }

                if (totalDuration != TimeSpan.Zero)
                {
                    var timeMatch = TimeRegex.Match(e.Data);
                    if (timeMatch.Success &&
                        int.TryParse(timeMatch.Groups[1].Value, out int ch) &&
                        int.TryParse(timeMatch.Groups[2].Value, out int cm) &&
                        int.TryParse(timeMatch.Groups[3].Value, out int cs) &&
                        int.TryParse(timeMatch.Groups[4].Value, out int cms))
                    {
                        var currentTime = new TimeSpan(0, ch, cm, cs, cms * 10);
                        double pct = Math.Clamp(currentTime.TotalMilliseconds / totalDuration.TotalMilliseconds * 100.0, 0.0, 100.0);
                        progress?.Report(pct);
                    }
                }
            };

            process.Start();
            process.BeginErrorReadLine();

            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(true); } catch { }
                throw;
            }

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"FFmpeg exited with non-zero code {process.ExitCode}.");
            }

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
                    SourcePath = sourcePath,
                    DestinationPath = destinationPath,
                    OriginalSizeBytes = originalSize,
                    CompressedSizeBytes = compressedSize
                };
            }
            else
            {
                if (File.Exists(destinationPath))
                {
                    File.Delete(destinationPath);
                }
                File.Copy(sourcePath, destinationPath);
                return new CompressionResult
                {
                    SourcePath = sourcePath,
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
}


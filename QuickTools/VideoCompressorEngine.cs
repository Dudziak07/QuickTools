using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ImageConverter;

/// <summary>
/// A high-performance engine for compressing video files using FFmpeg.
/// </summary>
public static class VideoCompressorEngine
{
    private static string? _cachedFFmpegPath;
    private static readonly Regex DurationRegex = new(@"Duration:\s*(\d{2}):(\d{2}):(\d{2})\.(\d{2})", RegexOptions.Compiled);
    private static readonly Regex TimeRegex = new(@"time=\s*(\d{2}):(\d{2}):(\d{2})\.(\d{2})", RegexOptions.Compiled);

    public static string GetFFmpegPath()
    {
        if (_cachedFFmpegPath != null && File.Exists(_cachedFFmpegPath))
        {
            return _cachedFFmpegPath;
        }

        // 1. Check LocalApplicationData folder
        string appDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QuickTools"
        );
        string appDataPath = Path.Combine(appDataFolder, "ffmpeg.exe");
        if (File.Exists(appDataPath))
        {
            _cachedFFmpegPath = appDataPath;
            return appDataPath;
        }

        // 2. Check current directory
        string localPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
        if (File.Exists(localPath))
        {
            _cachedFFmpegPath = localPath;
            return localPath;
        }

        // 3. Check system PATH
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (pathEnv != null)
        {
            foreach (var path in pathEnv.Split(Path.PathSeparator))
            {
                try
                {
                    string testPath = Path.Combine(path.Trim(), "ffmpeg.exe");
                    if (File.Exists(testPath))
                    {
                        _cachedFFmpegPath = testPath;
                        return testPath;
                    }
                }
                catch { }
            }
        }

        return appDataPath; // Fallback location where we will extract it
    }

    public static bool IsFFmpegAvailable()
    {
        string path = GetFFmpegPath();
        if (File.Exists(path))
        {
            return true;
        }

        // Check if ffmpeg is in path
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
                    RedirectStandardOutput = true
                }
            };
            process.Start();
            process.WaitForExit();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static async Task ExtractFFmpegAsync(Action<double>? onProgress)
    {
        string targetPath = GetFFmpegPath();
        string? targetDir = Path.GetDirectoryName(targetPath);
        
        if (targetDir != null && !Directory.Exists(targetDir))
        {
            Directory.CreateDirectory(targetDir);
        }

        await Task.Run(() =>
        {
            var assembly = typeof(VideoCompressorEngine).Assembly;
            using (var stream = assembly.GetManifestResourceStream("ffmpeg.exe"))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("Embedded resource 'ffmpeg.exe' not found in assembly.");
                }

                long totalBytes = stream.Length;
                using (var fileStream = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
                {
                    byte[] buffer = new byte[8192];
                    long totalRead = 0;
                    int read;

                    while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        fileStream.Write(buffer, 0, read);
                        totalRead += read;

                        if (onProgress != null && totalBytes > 0)
                        {
                            double progress = (double)totalRead / totalBytes * 100.0;
                            onProgress(progress);
                        }
                    }
                }
            }
            _cachedFFmpegPath = targetPath;
        });
    }

    public static async Task CompressVideoAsync(
        string sourcePath, 
        string destPath, 
        int compressionRatio, 
        bool stripMetadata, 
        Action<double> onProgress, 
        CancellationToken ct = default)
    {
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("Source video file not found.", sourcePath);
        }

        // Map compressionRatio (1-100) to CRF (18-51)
        // 1% compression -> CRF 18 (highest quality)
        // 100% compression -> CRF 51 (lowest quality)
        int crf = 18 + (int)Math.Round((compressionRatio - 1) * 33.0 / 99.0);

        string ffmpegPath = GetFFmpegPath();

        // Build FFmpeg command arguments
        // -i "input" -vcodec libx264 -crf {crf} -preset medium -c:a aac -b:a 128k -y "output"
        // If stripMetadata is true: add -map_metadata -1
        string metadataArg = stripMetadata ? "-map_metadata -1" : "";
        string args = $"-i \"{sourcePath}\" -vcodec libx264 -crf {crf} -preset medium {metadataArg} -c:a aac -b:a 128k -y \"{destPath}\"";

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

        process.ErrorDataReceived += (sender, e) =>
        {
            if (string.IsNullOrEmpty(e.Data)) return;

            // Parse Duration
            if (totalDuration == TimeSpan.Zero)
            {
                var durationMatch = DurationRegex.Match(e.Data);
                if (durationMatch.Success)
                {
                    int hours = int.Parse(durationMatch.Groups[1].Value);
                    int minutes = int.Parse(durationMatch.Groups[2].Value);
                    int seconds = int.Parse(durationMatch.Groups[3].Value);
                    int milliseconds = int.Parse(durationMatch.Groups[4].Value) * 10;
                    totalDuration = new TimeSpan(0, hours, minutes, seconds, milliseconds);
                }
            }

            // Parse Current Time
            if (totalDuration != TimeSpan.Zero)
            {
                var timeMatch = TimeRegex.Match(e.Data);
                if (timeMatch.Success)
                {
                    int hours = int.Parse(timeMatch.Groups[1].Value);
                    int minutes = int.Parse(timeMatch.Groups[2].Value);
                    int seconds = int.Parse(timeMatch.Groups[3].Value);
                    int milliseconds = int.Parse(timeMatch.Groups[4].Value) * 10;
                    var currentTime = new TimeSpan(0, hours, minutes, seconds, milliseconds);

                    double pct = currentTime.TotalMilliseconds / totalDuration.TotalMilliseconds * 100.0;
                    pct = Math.Clamp(pct, 0.0, 100.0);
                    onProgress(pct);
                }
            }
        };

        process.Start();
        process.BeginErrorReadLine();

        // Run until completed or cancelled
        try
        {
            await process.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(); } catch { }
            throw;
        }

        if (process.ExitCode != 0)
        {
            throw new Exception($"FFmpeg exited with error code {process.ExitCode}");
        }
    }
}

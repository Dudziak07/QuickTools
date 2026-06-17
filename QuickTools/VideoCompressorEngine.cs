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

        // 1. Check current directory
        string localPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
        if (File.Exists(localPath))
        {
            _cachedFFmpegPath = localPath;
            return localPath;
        }

        // 2. Check ffmpeg subfolder
        string subfolderPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg", "ffmpeg.exe");
        if (File.Exists(subfolderPath))
        {
            _cachedFFmpegPath = subfolderPath;
            return subfolderPath;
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

        return "ffmpeg.exe"; // Fallback
    }

    public static bool IsFFmpegAvailable()
    {
        string path = GetFFmpegPath();
        if (path == "ffmpeg.exe" || !File.Exists(path))
        {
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
        return File.Exists(path);
    }

    public static async Task DownloadFFmpegAsync(Action<double>? onProgress)
    {
        string zipUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";
        string tempZip = Path.Combine(Path.GetTempPath(), $"ffmpeg_{Guid.NewGuid()}.zip");
        string targetDir = AppDomain.CurrentDomain.BaseDirectory;

        using (var client = new HttpClient())
        {
            client.Timeout = TimeSpan.FromMinutes(10);
            using (var response = await client.GetAsync(zipUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                long? totalBytes = response.Content.Headers.ContentLength;

                using (var contentStream = await response.Content.ReadAsStreamAsync())
                using (var fileStream = new FileStream(tempZip, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
                {
                    var buffer = new byte[8192];
                    long totalRead = 0;
                    int read;

                    while ((read = await contentStream.ReadAsync(buffer, 0, buffer.Length)) > 0)
                    {
                        await fileStream.WriteAsync(buffer, 0, read);
                        totalRead += read;

                        if (totalBytes.HasValue && onProgress != null)
                        {
                            double progress = (double)totalRead / totalBytes.Value * 100.0;
                            onProgress(progress);
                        }
                    }
                }
            }
        }

        await Task.Run(() =>
        {
            using (var archive = ZipFile.OpenRead(tempZip))
            {
                foreach (var entry in archive.Entries)
                {
                    if (entry.FullName.EndsWith("ffmpeg.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        string targetPath = Path.Combine(targetDir, "ffmpeg.exe");
                        if (File.Exists(targetPath))
                        {
                            File.Delete(targetPath);
                        }
                        entry.ExtractToFile(targetPath, true);
                        _cachedFFmpegPath = targetPath;
                        break;
                    }
                }
            }

            try { File.Delete(tempZip); } catch { }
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

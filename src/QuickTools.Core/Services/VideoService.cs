using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Common;
using QuickTools.Core.Models;

namespace QuickTools.Core.Services;

/// <summary>
/// Video compression service implementation invoking external FFmpeg binary with GPU acceleration support.
/// </summary>
public class VideoService : IVideoService
{
    private readonly ILogger<VideoService> _logger;
    private string? _cachedExecutablePath;
    private FrozenSet<string>? _availableEncoders;
    private readonly ConcurrentDictionary<(VideoCodec Codec, VideoHardwareAcceleration Pref), string> _encoderCache = new();
    private readonly Lock _probeLock = new();

    private static readonly FrozenSet<string> VideoExtensions = new[]
    {
        ".mp4", ".mkv", ".mov", ".avi", ".webm", ".m4v", ".wmv", ".flv", ".ts"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> PreservedContainers = new[]
    {
        ".mp4", ".mkv", ".mov"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly Regex DurationRegex = new(@"Duration:\s*(\d{2}):(\d{2}):(\d{2})\.(\d{2})", RegexOptions.Compiled);
    private static readonly Regex TimeRegex = new(@"time=\s*(\d{2}):(\d{2}):(\d{2})\.(\d{2})", RegexOptions.Compiled);

    public IReadOnlySet<string> SupportedExtensions => VideoExtensions;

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
    public string DetectHardwareEncoder(
        VideoCodec codec = VideoCodec.H264,
        VideoHardwareAcceleration preference = VideoHardwareAcceleration.Auto)
    {
        string cpuEncoder = GetCpuEncoder(codec);
        if (preference == VideoHardwareAcceleration.CpuOnly)
        {
            return cpuEncoder;
        }

        if (_encoderCache.TryGetValue((codec, preference), out string? cached))
        {
            return cached;
        }

        string? ffmpegPath = ResolveFfmpegPath();
        if (string.IsNullOrEmpty(ffmpegPath))
        {
            return cpuEncoder;
        }

        lock (_probeLock)
        {
            if (_encoderCache.TryGetValue((codec, preference), out cached))
            {
                return cached;
            }

            FrozenSet<string> available = GetAvailableEncoders(ffmpegPath);
            string[] candidates = GetCandidateEncoders(codec, preference);

            string resolved = cpuEncoder;
            foreach (string candidate in candidates)
            {
                if (!available.Contains(candidate)) continue;
                if (candidate.EndsWith("_vaapi", StringComparison.OrdinalIgnoreCase) &&
                    (!OperatingSystem.IsLinux() || !File.Exists("/dev/dri/renderD128")))
                {
                    continue;
                }

                if (ProbeEncoder(ffmpegPath, candidate))
                {
                    resolved = candidate;
                    _logger.LogInformation("Selected working FFmpeg encoder: {Encoder}", candidate);
                    break;
                }
            }

            _encoderCache[(codec, preference)] = resolved;
            return resolved;
        }
    }

    /// <summary>
    /// Builds FFmpeg CLI arguments for the specified encoder and compression options.
    /// </summary>
    public static string BuildFfmpegArguments(
        string sourcePath,
        string outputPath,
        CompressionOptions options,
        string encoder)
    {
        int crf = 18 + (int)Math.Round((Math.Clamp(options.CompressionRatio, 1, 100) - 1) * 33.0 / 99.0);
        string metadataArg = options.StripMetadata ? "-map_metadata -1 " : string.Empty;

        string prefixArg = string.Empty;
        string videoArgs;

        if (encoder.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase))
        {
            videoArgs = $"-c:v {encoder} -rc vbr -cq {crf} -preset p5";
        }
        else if (encoder.EndsWith("_amf", StringComparison.OrdinalIgnoreCase))
        {
            videoArgs = $"-c:v {encoder} -rc cqp -qp_i {crf} -qp_p {crf} -quality balanced";
        }
        else if (encoder.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase))
        {
            videoArgs = $"-c:v {encoder} -global_quality {crf} -preset medium";
        }
        else if (encoder.EndsWith("_vaapi", StringComparison.OrdinalIgnoreCase))
        {
            prefixArg = "-vaapi_device /dev/dri/renderD128 ";
            videoArgs = $"-vf \"format=nv12,hwupload\" -c:v {encoder} -qp {crf}";
        }
        else
        {
            videoArgs = $"-c:v {encoder} -crf {crf} -preset medium";
        }

        return $"{prefixArg}-i \"{sourcePath}\" {videoArgs} {metadataArg}-c:a aac -b:a 128k -y \"{outputPath}\"";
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

        string? ffmpegPath = ResolveFfmpegPath();
        if (string.IsNullOrEmpty(ffmpegPath))
        {
            throw new FileNotFoundException(
                "FFmpeg executable was not found. Please ensure FFmpeg is installed in PATH or placed in '%LOCALAPPDATA%\\QuickTools\\bin\\ffmpeg.exe'.");
        }

        long originalSize = new FileInfo(sourcePath).Length;
        string sourceExt = Path.GetExtension(sourcePath);
        string tempExt = PreservedContainers.Contains(sourceExt) ? sourceExt.ToLowerInvariant() : ".mp4";
        string tempFile = TempFileManager.CreateTempFilePath(tempExt);

        string encoder = DetectHardwareEncoder(options.VideoCodec, options.HardwareAcceleration);
        string cpuFallback = GetCpuEncoder(options.VideoCodec);

        try
        {
            int exitCode = await RunFfmpegAsync(ffmpegPath, sourcePath, tempFile, options, encoder, progress, cancellationToken);

            // Automatic CPU fallback if a hardware encoder fails at runtime
            if (exitCode != 0 && !encoder.Equals(cpuFallback, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Hardware encoder {Encoder} failed (exit code {ExitCode}); falling back to CPU encoder {CpuEncoder}.", encoder, exitCode, cpuFallback);
                if (File.Exists(tempFile))
                {
                    try { File.Delete(tempFile); } catch { }
                }

                exitCode = await RunFfmpegAsync(ffmpegPath, sourcePath, tempFile, options, cpuFallback, progress, cancellationToken);
            }

            if (exitCode != 0)
            {
                throw new InvalidOperationException($"FFmpeg exited with non-zero code {exitCode}.");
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

    private string? ResolveFfmpegPath()
    {
        string? ffmpegPath = GetExecutablePath();
        if (!string.IsNullOrEmpty(ffmpegPath))
        {
            return ffmpegPath;
        }
        return IsAvailable() ? "ffmpeg" : null;
    }

    private static string GetCpuEncoder(VideoCodec codec) =>
        codec == VideoCodec.H265 ? "libx265" : "libx264";

    private static string[] GetCandidateEncoders(VideoCodec codec, VideoHardwareAcceleration preference)
    {
        string prefix = codec == VideoCodec.H265 ? "hevc" : "h264";
        return preference switch
        {
            VideoHardwareAcceleration.Nvenc => [$"{prefix}_nvenc"],
            VideoHardwareAcceleration.Amf => [$"{prefix}_amf"],
            VideoHardwareAcceleration.Qsv => [$"{prefix}_qsv"],
            VideoHardwareAcceleration.Vaapi => [$"{prefix}_vaapi"],
            VideoHardwareAcceleration.CpuOnly => [],
            _ => [$"{prefix}_nvenc", $"{prefix}_amf", $"{prefix}_qsv", $"{prefix}_vaapi"]
        };
    }

    private FrozenSet<string> GetAvailableEncoders(string ffmpegPath)
    {
        if (_availableEncoders != null)
        {
            return _availableEncoders;
        }

        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ffmpegPath,
                    Arguments = "-hide_banner -encoders",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            process.Start();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(5000);

            string[] knownHw =
            [
                "h264_nvenc", "hevc_nvenc",
                "h264_amf", "hevc_amf",
                "h264_qsv", "hevc_qsv",
                "h264_vaapi", "hevc_vaapi"
            ];

            HashSet<string> found = [with(StringComparer.OrdinalIgnoreCase)];
            foreach (string enc in knownHw)
            {
                if (output.Contains(enc, StringComparison.OrdinalIgnoreCase))
                {
                    found.Add(enc);
                }
            }

            _availableEncoders = found.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
            return _availableEncoders;
        }
        catch
        {
            _availableEncoders = FrozenSet<string>.Empty;
            return _availableEncoders;
        }
    }

    private static bool ProbeEncoder(string ffmpegPath, string encoder)
    {
        try
        {
            string probeArgs = encoder.EndsWith("_vaapi", StringComparison.OrdinalIgnoreCase)
                ? $"-hide_banner -loglevel error -vaapi_device /dev/dri/renderD128 -f lavfi -i color=c=black:s=64x64:d=0.04 -vf \"format=nv12,hwupload\" -frames:v 1 -c:v {encoder} -f null -"
                : $"-hide_banner -loglevel error -f lavfi -i color=c=black:s=64x64:d=0.04 -frames:v 1 -c:v {encoder} -f null -";

            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ffmpegPath,
                    Arguments = probeArgs,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            process.Start();
            bool exited = process.WaitForExit(5000);
            if (!exited)
            {
                try { process.Kill(true); } catch { }
                return false;
            }
            return process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<int> RunFfmpegAsync(
        string ffmpegPath,
        string sourcePath,
        string tempFile,
        CompressionOptions options,
        string encoder,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        string args = BuildFfmpegArguments(sourcePath, tempFile, options, encoder);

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

        return process.ExitCode;
    }
}

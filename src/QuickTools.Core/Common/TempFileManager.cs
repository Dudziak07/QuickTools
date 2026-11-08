using System;
using System.IO;

namespace QuickTools.Core.Common;

/// <summary>
/// Provides centralized management and cleanup for temporary files used during file conversions and compressions.
/// Prevents disk pollution across desktop application runs and continuous containerized web deployments.
/// </summary>
public static class TempFileManager
{
    private static readonly string TempDir = Path.Combine(Path.GetTempPath(), "QuickTools_Temp");

    /// <summary>
    /// Gets the absolute path to the dedicated QuickTools temporary directory, ensuring it exists.
    /// </summary>
    public static string GetTempDirectory()
    {
        try
        {
            if (!Directory.Exists(TempDir))
            {
                Directory.CreateDirectory(TempDir);
            }
        }
        catch { }
        return TempDir;
    }

    /// <summary>
    /// Generates a new unique temporary file path within the dedicated QuickTools temporary directory.
    /// </summary>
    public static string CreateTempFilePath(string extension)
    {
        if (!string.IsNullOrEmpty(extension) && !extension.StartsWith('.'))
        {
            extension = "." + extension;
        }

        string dir = GetTempDirectory();
        return Path.Combine(dir, $"qt_{Guid.NewGuid():N}{extension}");
    }

    /// <summary>
    /// Safely deletes a file if it exists, silently ignoring errors if locked or in use.
    /// </summary>
    public static void SafeDelete(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;

        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch { }
    }

    /// <summary>
    /// Deletes orphaned temporary files. If <paramref name="maxAge"/> is specified, only files older than that age are purged.
    /// </summary>
    public static void CleanupOrphanedFiles(TimeSpan? maxAge = null)
    {
        try
        {
            if (!Directory.Exists(TempDir)) return;

            var dirInfo = new DirectoryInfo(TempDir);
            DateTime threshold = maxAge.HasValue ? DateTime.UtcNow - maxAge.Value : DateTime.MaxValue;

            foreach (var file in dirInfo.EnumerateFiles("qt_*"))
            {
                try
                {
                    if (!maxAge.HasValue || file.LastWriteTimeUtc < threshold)
                    {
                        file.Delete();
                    }
                }
                catch { }
            }
        }
        catch { }
    }
}

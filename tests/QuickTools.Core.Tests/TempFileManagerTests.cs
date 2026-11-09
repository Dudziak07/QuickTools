using QuickTools.Core.Common;
using Xunit;

namespace QuickTools.Core.Tests;

public class TempFileManagerTests
{
    [Fact]
    public void GetTempDirectory_ReturnsExistingDirectory()
    {
        string dir = TempFileManager.GetTempDirectory();

        Assert.False(string.IsNullOrWhiteSpace(dir));
        Assert.True(Directory.Exists(dir));
        Assert.EndsWith("QuickTools_Temp", dir);
    }

    [Theory]
    [InlineData(".png", ".png")]
    [InlineData("jpg", ".jpg")]
    [InlineData(".pdf", ".pdf")]
    [InlineData("", "")]
    public void CreateTempFilePath_AppendsNormalizedExtensionAndReturnsUniquePath(string ext, string expectedEnding)
    {
        string path1 = TempFileManager.CreateTempFilePath(ext);
        string path2 = TempFileManager.CreateTempFilePath(ext);

        Assert.NotEqual(path1, path2);
        Assert.StartsWith(TempFileManager.GetTempDirectory(), path1);
        Assert.EndsWith(expectedEnding, path1);
    }

    [Fact]
    public void SafeDelete_DeletesExistingFile()
    {
        string tempPath = TempFileManager.CreateTempFilePath(".tmp");
        File.WriteAllText(tempPath, "temp content");
        Assert.True(File.Exists(tempPath));

        TempFileManager.SafeDelete(tempPath);

        Assert.False(File.Exists(tempPath));
    }

    [Fact]
    public void SafeDelete_HandlesNullOrNonExistentFileWithoutThrowing()
    {
        TempFileManager.SafeDelete(null);
        TempFileManager.SafeDelete(string.Empty);
        TempFileManager.SafeDelete(Path.Combine(TempFileManager.GetTempDirectory(), "non_existent_file.tmp"));
    }

    [Fact]
    public void CleanupOrphanedFiles_WithMaxAge_PurgesOlderFiles()
    {
        string oldFile = TempFileManager.CreateTempFilePath(".old");
        File.WriteAllText(oldFile, "old data");

        // Simulate file age older than 1 hour
        File.SetLastWriteTimeUtc(oldFile, DateTime.UtcNow.AddHours(-2));

        string freshFile = TempFileManager.CreateTempFilePath(".fresh");
        File.WriteAllText(freshFile, "fresh data");

        TempFileManager.CleanupOrphanedFiles(TimeSpan.FromMinutes(30));

        Assert.False(File.Exists(oldFile));
        Assert.True(File.Exists(freshFile));

        // Clean up fresh file
        TempFileManager.SafeDelete(freshFile);
    }
}

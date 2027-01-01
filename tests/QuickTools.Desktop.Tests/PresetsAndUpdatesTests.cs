using QuickTools.Core.Services;
using QuickTools.Desktop.ViewModels;
using Xunit;

namespace QuickTools.Desktop.Tests;

public class PresetsAndUpdatesTests
{
    [Theory]
    [InlineData("Archive", 10, false)]
    [InlineData("Balanced", 65, true)]
    [InlineData("Maximum", 85, true)]
    public void CompressorViewModel_SelectedPreset_UpdatesRatioAndMetadata(string preset, int expectedRatio, bool expectedStrip)
    {
        var pdf = new PdfService();
        var img = new ImageService();
        var vid = new VideoService();
        var comp = new FileCompressionService(pdf, img, vid);
        var vm = new CompressorViewModel(comp, vid);

        vm.SelectedPreset = preset;

        Assert.Equal(expectedRatio, vm.CompressionRatio);
        Assert.Equal(expectedStrip, vm.StripMetadata);

        vm.CompressionRatio = 42;
        Assert.Equal("Custom", vm.SelectedPreset);
    }

    [Theory]
    [InlineData("1.2.1", "v1.3.0", true)]
    [InlineData("1.2.1", "v1.2.2", true)]
    [InlineData("1.2.1", "v1.2.1", false)]
    [InlineData("1.2.1", "v1.2.0", false)]
    [InlineData("1.2.1", "v1.3.0-preview.1", true)]
    [InlineData("1.2.1", "", false)]
    [InlineData("1.2.1", "invalid", false)]
    public void SettingsViewModel_IsNewerVersion_ComparesCorrectly(string current, string latestTag, bool expected)
    {
        var currentVer = Version.Parse(current);
        Assert.Equal(expected, SettingsViewModel.IsNewerVersion(currentVer, latestTag));
    }
}

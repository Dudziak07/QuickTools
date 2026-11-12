using System.IO;
using QuickTools.Core.Services;
using QuickTools.Desktop.ViewModels;
using Xunit;

namespace QuickTools.Desktop.Tests;

public class ViewModelsTests
{
    [Fact]
    public void CompressorItemViewModel_FormatSize_FormatsBytesCorrectly()
    {
        string kb = CompressorItemViewModel.FormatSize(2048);
        string mb = CompressorItemViewModel.FormatSize(5 * 1024 * 1024);

        Assert.Equal("2 KB", kb);
        Assert.Equal("5.0 MB", mb);
    }

    [Fact]
    public void CompressorViewModel_AddAndClearFiles_UpdatesCollection()
    {
        var pdf = new PdfService();
        var img = new ImageService();
        var vid = new VideoService();
        var comp = new FileCompressionService(pdf, img, vid);

        var vm = new CompressorViewModel(comp, vid);

        Assert.Empty(vm.Files);
        Assert.False(vm.HasFiles);

        vm.AddFile("C:\\test\\file1.png");
        vm.AddFile("C:\\test\\file2.pdf");

        Assert.Equal(2, vm.Files.Count);
        Assert.True(vm.HasFiles);

        // Disallow duplicates
        vm.AddFile("C:\\test\\file1.png");
        Assert.Equal(2, vm.Files.Count);

        vm.ClearFiles();
        Assert.Empty(vm.Files);
        Assert.False(vm.HasFiles);
    }

    [Fact]
    public void ImageConverterViewModel_FormatAndDestination_ManageState()
    {
        var img = new ImageService();
        var vm = new ImageConverterViewModel(img);

        Assert.Equal("JPG", vm.SelectedFormat);
        Assert.True(vm.SaveToSourceDir);
        Assert.False(vm.SaveToCustomDir);

        vm.SaveToCustomDir = true;
        Assert.True(vm.SaveToCustomDir);
        Assert.False(vm.SaveToSourceDir);

        vm.CustomDestDir = "C:\\CustomOut";
        Assert.Equal("C:\\CustomOut", vm.DisplayDestDir);

        vm.SelectedFormat = "WebP";
        Assert.Equal("WebP", vm.SelectedFormat);
    }

    [Fact]
    public void PdfToolsViewModel_GeneratePassword_RespectsRules()
    {
        var pdf = new PdfService();
        var vm = new PdfToolsViewModel(pdf);

        vm.GenLength = 24;
        vm.GenUpper = true;
        vm.GenLower = true;
        vm.GenDigits = true;
        vm.GenSpecial = true;

        vm.GeneratePassword();

        Assert.Equal(24, vm.GeneratedPassword.Length);
        Assert.NotEmpty(vm.GeneratedPassword);

        // Digits only
        vm.GenLength = 8;
        vm.GenUpper = false;
        vm.GenLower = false;
        vm.GenDigits = true;
        vm.GenSpecial = false;

        vm.GeneratePassword();

        Assert.Equal(8, vm.GeneratedPassword.Length);
        Assert.All(vm.GeneratedPassword, ch => Assert.True(char.IsDigit(ch)));
    }

    [Fact]
    public void PdfToolsViewModel_MergeFiles_ManagesListAndReordering()
    {
        var pdf = new PdfService();
        var vm = new PdfToolsViewModel(pdf);

        vm.AddMergeFile("C:\\doc1.pdf");
        vm.AddMergeFile("C:\\doc2.pdf");

        Assert.Equal(2, vm.MergeFiles.Count);
        Assert.Equal("doc1.pdf", vm.MergeFiles[0].FileName);
        Assert.Equal("doc2.pdf", vm.MergeFiles[1].FileName);

        vm.SelectedMergeFile = vm.MergeFiles[1];
        vm.MoveMergeUpCommand.Execute(null);

        Assert.Equal("doc2.pdf", vm.MergeFiles[0].FileName);
        Assert.Equal("doc1.pdf", vm.MergeFiles[1].FileName);
    }

    [Fact]
    public void PdfToolsViewModel_CommandsAndBindings_WorkCorrectly()
    {
        var pdf = new PdfService();
        var vm = new PdfToolsViewModel(pdf);

        Assert.Equal(System.Windows.Visibility.Visible, vm.MergeWatermarkVisibility);
        Assert.Equal(System.Windows.Visibility.Visible, vm.EncryptWatermarkVisibility);
        Assert.Equal(System.Windows.Visibility.Visible, vm.ImagesWatermarkVisibility);

        vm.AddEncryptFile("C:\\a.pdf");
        vm.AddEncryptFile("C:\\b.pdf");
        Assert.Equal(System.Windows.Visibility.Collapsed, vm.EncryptWatermarkVisibility);
        vm.SelectedEncryptFile = vm.EncryptFiles[1];
        vm.MoveEncryptUpCommand.Execute(null);
        Assert.Equal("b.pdf", vm.EncryptFiles[0].FileName);

        vm.AddImage("C:\\img1.png");
        vm.AddImage("C:\\img2.png");
        Assert.Equal(System.Windows.Visibility.Collapsed, vm.ImagesWatermarkVisibility);
        vm.SelectedImagesToPdfFile = vm.ImagesToPdfFiles[0];
        vm.MoveImageDownCommand.Execute(null);
        Assert.Equal("img1.png", vm.ImagesToPdfFiles[1].FileName);

        vm.UseGeneratedPasswordCommand.Execute(null);
        Assert.Equal(vm.GeneratedPassword, vm.EncryptPassword);

        vm.RotateAngleTag = "180";
        Assert.Equal(180, vm.RotateAngle);

        vm.PdfToImagesDpiTag = "300";
        Assert.Equal(300, vm.PdfToImagesDpi);
    }

    [Fact]
    public void SettingsViewModel_LoadsDefaults()
    {
        var vm = new SettingsViewModel();
        Assert.NotNull(vm.DefaultOutputDir);
        Assert.True(vm.IsThemeSystem || vm.IsThemeDark || vm.IsThemeLight);
        Assert.True(vm.IsLangSystem || vm.IsLangPolish || vm.IsLangEnglish);
    }
}

using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using QuickTools.Desktop.ViewModels;

namespace QuickTools.Desktop.Views;

/// <summary>
/// A graphical WPF UserControl providing the interface for bulk image format conversions.
/// Bound to <see cref="ImageConverterViewModel"/>.
/// </summary>
public partial class ImageConverterView : UserControl
{
    public ImageConverterViewModel ViewModel { get; }

    public ImageConverterView()
    {
        InitializeComponent();

        ViewModel = App.Services.GetRequiredService<ImageConverterViewModel>();
        DataContext = ViewModel;

        ThemeAndLocaleManager.ResourceChanged += RefreshLocalizedTexts;
        RefreshLocalizedTexts();
    }

    private void RefreshLocalizedTexts()
    {
        TitleText.Text = TryFindResource("ImgTitle") as string ?? "IMAGE CONVERTER";
        SubtitleText.Text = TryFindResource("ImgSubtitle") as string ?? "Batch convert images between popular formats.";

        AddFilesBtn.Content = TryFindResource("AddFiles") as string ?? "Add Files...";
        AddFolderBtn.Content = TryFindResource("AddFolder") as string ?? "Add Folder...";
        ClearBtn.Content = TryFindResource("ClearList") as string ?? "Clear List";
        SameDirRadio.Content = TryFindResource("SaveSource") as string ?? "Save in source directory";
        CustomDirRadio.Content = TryFindResource("SaveCustom") as string ?? "Save in custom directory...";
        ConvertBtn.Content = TryFindResource("ConvertBtn") as string ?? "CONVERT IMAGES";
        CancelBtn.Content = TryFindResource("BtnCancel") as string ?? "Cancel";
        OpenLogBtn.Content = TryFindResource("OpenLog") as string ?? "Open Error Log";
        BrowseBtn.Content = TryFindResource("BrowseFolder") as string ?? "...";
    }

    private void OnFileListDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void OnFileListDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (dropped != null)
            {
                foreach (var path in dropped)
                {
                    if (Directory.Exists(path))
                    {
                        try
                        {
                            var files = Directory.GetFiles(path, "*.*", SearchOption.AllDirectories);
                            foreach (var f in files) ViewModel.AddFile(f);
                        }
                        catch { }
                    }
                    else if (File.Exists(path))
                    {
                        ViewModel.AddFile(path);
                    }
                }
            }
        }
    }
}

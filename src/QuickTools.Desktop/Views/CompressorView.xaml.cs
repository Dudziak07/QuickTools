using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using QuickTools.Desktop.ViewModels;

namespace QuickTools.Desktop.Views;

/// <summary>
/// A graphical WPF UserControl providing a unified interface for mixed lossless compression of images, PDFs, videos, and documents.
/// Bound to <see cref="CompressorViewModel"/>.
/// </summary>
public partial class CompressorView : UserControl
{
    public CompressorViewModel ViewModel { get; }

    public CompressorView()
    {
        InitializeComponent();

        ViewModel = App.Services.GetRequiredService<CompressorViewModel>();
        DataContext = ViewModel;

        ThemeAndLocaleManager.ResourceChanged += RefreshLocalization;
        RefreshLocalization();
    }

    private void RefreshLocalization()
    {
        TitleText.Text = TryFindResource("CompTitle") as string ?? "FILE COMPRESSOR";
        SubtitleText.Text = TryFindResource("CompSubtitle") as string ?? "Lossless compression for images and PDF documents to reduce file size.";

        AddBtn.Content = TryFindResource("AddFiles") as string ?? "Add Files...";
        AddFolderBtn.Content = TryFindResource("AddFolder") as string ?? "Add Folder...";
        ClearBtn.Content = TryFindResource("ClearList") as string ?? "Clear List";
        CompressBtn.Content = TryFindResource("CompBtn") as string ?? "COMPRESS FILES";
        CancelBtn.Content = TryFindResource("BtnCancel") as string ?? "Cancel";
        RemoveBtn.Content = TryFindResource("PdfMergeRemove") as string ?? "Remove";

        UpdateRatioLabelText();
    }

    private void UpdateRatioLabelText()
    {
        if (CompRatioLabel != null && CompRatioSlider != null)
        {
            string labelFormat = TryFindResource("CompRatioLabel") as string ?? "Compression Level: {0}";
            CompRatioLabel.Text = string.Format(labelFormat, (int)CompRatioSlider.Value);
        }
    }

    private void OnCompRatioSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateRatioLabelText();
    }

    private void OnDragOverCheck(object sender, DragEventArgs e)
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
                            foreach (var file in files) ViewModel.AddFile(file);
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

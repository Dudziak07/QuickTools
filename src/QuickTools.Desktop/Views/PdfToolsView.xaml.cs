using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using MagickFormat = ImageMagick.MagickFormat;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Models;
using QuickTools.Desktop.ViewModels;

namespace QuickTools.Desktop.Views;

/// <summary>
/// A graphical WPF user control providing an interface for all PDF-related operations.
/// </summary>
public partial class PdfToolsView : UserControl
{
    public PdfToolsViewModel ViewModel { get; }

    private readonly IPdfService _pdfService;

    private readonly List<string> _mergeFiles = new();
    private readonly List<string> _encryptFiles = new();
    private readonly List<string> _imagesToPdfFiles = new();

    private static readonly HashSet<string> SupportedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".heic", ".bmp", ".tiff", ".tif", ".gif", ".ico", ".tga"
    };

    public PdfToolsView()
    {
        InitializeComponent();

        _pdfService = App.Services.GetRequiredService<IPdfService>();
        ViewModel = App.Services.GetRequiredService<PdfToolsViewModel>();
        DataContext = ViewModel;

        StyleListBox(MergeListBox);
        StyleListBox(EncryptListBox);
        StyleListBox(ImagesListBox);

        // Initial default paths
        MergeDestTextBox.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, "merged.pdf");
        ExtractDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, "extracted.pdf");
        InsertDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, "modified.pdf");
        EncryptDestDirTxt.Text = ThemeAndLocaleManager.DefaultOutputDir;
        ImagesDestTextBox.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, "images_converted.pdf");
        RotateDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, "rotated.pdf");

        SplitDestDirTxt.Text = ThemeAndLocaleManager.DefaultOutputDir;
        DecryptDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, "decrypted.pdf");
        PdfToImagesDestDirTxt.Text = ThemeAndLocaleManager.DefaultOutputDir;

        UpdateGenLengthLabel((int)GenLengthSlider.Value);
    }

    private static void StyleListBox(ListBox listBox)
    {
        listBox.SetResourceReference(ListBox.BackgroundProperty, "InputBgBrush");
        listBox.SetResourceReference(ListBox.ForegroundProperty, "TextWhiteBrush");
        listBox.SetResourceReference(ListBox.BorderBrushProperty, "BorderBrush");
        listBox.HorizontalContentAlignment = HorizontalAlignment.Stretch;

        var itemStyle = new Style(typeof(ListBoxItem));
        itemStyle.Setters.Add(new Setter(ListBoxItem.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        itemStyle.Setters.Add(new Setter(ListBoxItem.BackgroundProperty, Brushes.Transparent));

        var template = new ControlTemplate(typeof(ListBoxItem));
        var borderFactory = new FrameworkElementFactory(typeof(Border), "ItemBorder");
        borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
        borderFactory.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        borderFactory.SetValue(Border.PaddingProperty, new Thickness(8, 6, 8, 6));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));

        var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        borderFactory.AppendChild(presenterFactory);
        template.VisualTree = borderFactory;

        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("ButtonHoverBgBrush"), "ItemBorder"));
        template.Triggers.Add(hoverTrigger);

        var selectedTrigger = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selectedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("AccentBrush"), "ItemBorder"));
        selectedTrigger.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        template.Triggers.Add(selectedTrigger);

        itemStyle.Setters.Add(new Setter(Control.TemplateProperty, template));
        listBox.ItemContainerStyle = itemStyle;
    }

    private static string FormatSize(long bytes)
    {
        double len = bytes;
        return len > 1024 * 1024 ? $"{(len / (1024 * 1024)):F1} MB" : $"{(len / 1024):F0} KB";
    }

    #region Tab 1: Merge PDFs

    private void OnMergeAddClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "PDF Documents|*.pdf"
        };
        if (dlg.ShowDialog() == true)
        {
            foreach (var file in dlg.FileNames)
            {
                if (!_mergeFiles.Contains(file))
                {
                    _mergeFiles.Add(file);
                }
            }
            UpdateMergeList();
        }
    }

    private void OnMergeRemoveClicked(object sender, RoutedEventArgs e)
    {
        var selectedIdx = MergeListBox.SelectedIndex;
        if (selectedIdx >= 0 && selectedIdx < _mergeFiles.Count)
        {
            _mergeFiles.RemoveAt(selectedIdx);
            UpdateMergeList();
            if (_mergeFiles.Count > 0)
            {
                MergeListBox.SelectedIndex = Math.Min(selectedIdx, _mergeFiles.Count - 1);
            }
        }
    }

    private void OnMergeMoveUpClicked(object sender, RoutedEventArgs e)
    {
        var idx = MergeListBox.SelectedIndex;
        if (idx > 0 && idx < _mergeFiles.Count)
        {
            var temp = _mergeFiles[idx];
            _mergeFiles[idx] = _mergeFiles[idx - 1];
            _mergeFiles[idx - 1] = temp;
            UpdateMergeList();
            MergeListBox.SelectedIndex = idx - 1;
        }
    }

    private void OnMergeMoveDownClicked(object sender, RoutedEventArgs e)
    {
        var idx = MergeListBox.SelectedIndex;
        if (idx >= 0 && idx < _mergeFiles.Count - 1)
        {
            var temp = _mergeFiles[idx];
            _mergeFiles[idx] = _mergeFiles[idx + 1];
            _mergeFiles[idx + 1] = temp;
            UpdateMergeList();
            MergeListBox.SelectedIndex = idx + 1;
        }
    }

    private void OnMergeClearClicked(object sender, RoutedEventArgs e)
    {
        _mergeFiles.Clear();
        UpdateMergeList();
    }

    private void UpdateMergeList()
    {
        MergeListBox.Items.Clear();
        foreach (var file in _mergeFiles)
        {
            var rowGrid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100, GridUnitType.Pixel) });

            var nameText = new TextBlock
            {
                Text = Path.GetFileName(file),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = file,
                Margin = new Thickness(2)
            };
            Grid.SetColumn(nameText, 0);
            rowGrid.Children.Add(nameText);

            string sizeStr = "Unknown";
            try
            {
                var fi = new FileInfo(file);
                sizeStr = FormatSize(fi.Length);
            }
            catch { }

            var sizeText = new TextBlock
            {
                Text = sizeStr,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Right,
                Margin = new Thickness(5, 0, 10, 0),
                Opacity = 0.6
            };
            Grid.SetColumn(sizeText, 1);
            rowGrid.Children.Add(sizeText);

            MergeListBox.Items.Add(rowGrid);
        }
        MergeDragDropWatermark.Visibility = _mergeFiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnMergeSaveAsClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "PDF Documents|*.pdf",
            DefaultExt = "pdf"
        };
        if (dlg.ShowDialog() == true)
        {
            MergeDestTextBox.Text = dlg.FileName;
        }
    }

    private async void OnMergeExecuteClicked(object sender, RoutedEventArgs e)
    {
        if (_mergeFiles.Count < 2)
        {
            string warnMsg = TryFindResource("PdfMsgAddMerge") as string ?? "Please add at least 2 PDF files to merge.";
            MessageBox.Show(warnMsg, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string dest = MergeDestTextBox.Text;
        if (string.IsNullOrWhiteSpace(dest))
        {
            string saveMsg = TryFindResource("PdfMsgSelectSave") as string ?? "Please select where to save the merged PDF document.";
            MessageBox.Show(saveMsg, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            await _pdfService.MergeAsync(_mergeFiles, dest);
            string successMsg = TryFindResource("PdfMsgMergeSuccess") as string ?? "PDF files merged successfully!";
            MessageBox.Show(successMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgMergeFailed") as string ?? "Failed to merge PDF files: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Tab 2: Extract Pages

    private void OnExtractSourceBrowseClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            ExtractSourceTxt.Text = dlg.FileName;
            ExtractDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_extracted.pdf");
        }
    }

    private void OnExtractDestBrowseClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
        if (dlg.ShowDialog() == true)
        {
            ExtractDestTxt.Text = dlg.FileName;
        }
    }

    private async void OnExtractExecuteClicked(object sender, RoutedEventArgs e)
    {
        string src = ExtractSourceTxt.Text;
        string dest = ExtractDestTxt.Text;
        string range = ExtractRangeTxt.Text;

        if (string.IsNullOrWhiteSpace(src) || !File.Exists(src))
        {
            string failSrc = TryFindResource("PdfMsgSelectSource") as string ?? "Please select a valid source PDF file.";
            MessageBox.Show(failSrc, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(range))
        {
            string failRange = TryFindResource("PdfMsgSelectRange") as string ?? "Please specify the page range to extract (e.g. 1-3, 5).";
            MessageBox.Show(failRange, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(dest))
        {
            string failDest = TryFindResource("PdfMsgSelectDest") as string ?? "Please select a destination path.";
            MessageBox.Show(failDest, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            await _pdfService.ExtractPagesAsync(src, dest, range);
            string okMsg = TryFindResource("PdfMsgExtractSuccess") as string ?? "Pages extracted successfully!";
            MessageBox.Show(okMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgExtractFailed") as string ?? "Failed to extract pages: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Tab 3: Insert Blank Page

    private void OnInsertSourceBrowseClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            InsertSourceTxt.Text = dlg.FileName;
            InsertDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_modified.pdf");
        }
    }

    private void OnInsertDestBrowseClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
        if (dlg.ShowDialog() == true)
        {
            InsertDestTxt.Text = dlg.FileName;
        }
    }

    private async void OnInsertExecuteClicked(object sender, RoutedEventArgs e)
    {
        string src = InsertSourceTxt.Text;
        string dest = InsertDestTxt.Text;
        string afterStr = InsertAfterTxt.Text;

        if (string.IsNullOrWhiteSpace(src) || !File.Exists(src))
        {
            string failSrc = TryFindResource("PdfMsgSelectSource") as string ?? "Please select a valid source PDF file.";
            MessageBox.Show(failSrc, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(afterStr, out int afterPage) || afterPage < 0)
        {
            string invalidPage = TryFindResource("PdfMsgInvalidPageNum") as string ?? "Please enter a valid page number (0 or greater).";
            MessageBox.Show(invalidPage, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(dest))
        {
            string failDest = TryFindResource("PdfMsgSelectDest") as string ?? "Please select a destination path.";
            MessageBox.Show(failDest, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            await _pdfService.InsertBlankPageAsync(src, dest, afterPage);
            string okMsg = TryFindResource("PdfMsgInsertSuccess") as string ?? "Blank page inserted successfully!";
            MessageBox.Show(okMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgInsertFailed") as string ?? "Failed to insert page: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Tab 4: Password & Encryption

    private void OnEncryptAddClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "PDF Documents|*.pdf"
        };
        if (dlg.ShowDialog() == true)
        {
            foreach (var file in dlg.FileNames)
            {
                if (!_encryptFiles.Contains(file))
                {
                    _encryptFiles.Add(file);
                }
            }
            UpdateEncryptList();
        }
    }

    private void OnEncryptRemoveClicked(object sender, RoutedEventArgs e)
    {
        var selectedIdx = EncryptListBox.SelectedIndex;
        if (selectedIdx >= 0 && selectedIdx < _encryptFiles.Count)
        {
            _encryptFiles.RemoveAt(selectedIdx);
            UpdateEncryptList();
            if (_encryptFiles.Count > 0)
            {
                EncryptListBox.SelectedIndex = Math.Min(selectedIdx, _encryptFiles.Count - 1);
            }
        }
    }

    private void OnEncryptMoveUpClicked(object sender, RoutedEventArgs e)
    {
        var idx = EncryptListBox.SelectedIndex;
        if (idx > 0 && idx < _encryptFiles.Count)
        {
            var temp = _encryptFiles[idx];
            _encryptFiles[idx] = _encryptFiles[idx - 1];
            _encryptFiles[idx - 1] = temp;
            UpdateEncryptList();
            EncryptListBox.SelectedIndex = idx - 1;
        }
    }

    private void OnEncryptMoveDownClicked(object sender, RoutedEventArgs e)
    {
        var idx = EncryptListBox.SelectedIndex;
        if (idx >= 0 && idx < _encryptFiles.Count - 1)
        {
            var temp = _encryptFiles[idx];
            _encryptFiles[idx] = _encryptFiles[idx + 1];
            _encryptFiles[idx + 1] = temp;
            UpdateEncryptList();
            EncryptListBox.SelectedIndex = idx + 1;
        }
    }

    private void OnEncryptClearClicked(object sender, RoutedEventArgs e)
    {
        _encryptFiles.Clear();
        UpdateEncryptList();
    }

    private void OnEncryptBrowseDestClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Select Destination Directory" };
        if (dlg.ShowDialog() == true)
        {
            EncryptDestDirTxt.Text = dlg.FolderName;
        }
    }

    private void UpdateEncryptList()
    {
        EncryptListBox.Items.Clear();
        foreach (var file in _encryptFiles)
        {
            var rowGrid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100, GridUnitType.Pixel) });

            var nameText = new TextBlock
            {
                Text = Path.GetFileName(file),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = file,
                Margin = new Thickness(2)
            };
            Grid.SetColumn(nameText, 0);
            rowGrid.Children.Add(nameText);

            string sizeStr = "Unknown";
            try
            {
                var fi = new FileInfo(file);
                sizeStr = FormatSize(fi.Length);
            }
            catch { }

            var sizeText = new TextBlock
            {
                Text = sizeStr,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Right,
                Margin = new Thickness(5, 0, 10, 0),
                Opacity = 0.6
            };
            Grid.SetColumn(sizeText, 1);
            rowGrid.Children.Add(sizeText);

            EncryptListBox.Items.Add(rowGrid);
        }
        EncryptDragDropWatermark.Visibility = _encryptFiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnGenLengthSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateGenLengthLabel((int)e.NewValue);
    }

    private void UpdateGenLengthLabel(int length)
    {
        if (GenLengthLabel != null)
        {
            string template = TryFindResource("PdfGenLength") as string ?? "Password length: {0}";
            GenLengthLabel.Text = string.Format(template, length);
        }
    }

    private void OnGeneratePasswordClicked(object sender, RoutedEventArgs e)
    {
        int len = (int)GenLengthSlider.Value;
        bool upper = GenUpperCheck.IsChecked == true;
        bool lower = GenLowerCheck.IsChecked == true;
        bool numbers = GenNumbersCheck.IsChecked == true;
        bool symbols = GenSymbolsCheck.IsChecked == true;

        GeneratedPasswordTxt.Text = GeneratePassword(len, upper, lower, numbers, symbols);
    }

    private static string GeneratePassword(int length, bool useUpper, bool useLower, bool useNumbers, bool useSymbols)
    {
        var charSet = new System.Text.StringBuilder();
        if (useLower) charSet.Append("abcdefghijklmnopqrstuvwxyz");
        if (useUpper) charSet.Append("ABCDEFGHIJKLMNOPQRSTUVWXYZ");
        if (useNumbers) charSet.Append("0123456789");
        if (useSymbols) charSet.Append("!@#$%^&*()_+-=[]{}|;:,.<>?");

        if (charSet.Length == 0) return string.Empty;

        var rand = new Random();
        var password = new System.Text.StringBuilder();
        for (int i = 0; i < length; i++)
        {
            int idx = rand.Next(charSet.Length);
            password.Append(charSet[idx]);
        }
        return password.ToString();
    }

    private void OnCopyPasswordClicked(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(GeneratedPasswordTxt.Text))
        {
            try
            {
                Clipboard.SetText(GeneratedPasswordTxt.Text);
                string okMsg = TryFindResource("PdfMsgCopied") as string ?? "Password copied to clipboard!";
                MessageBox.Show(okMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void OnApplyUserPasswordClicked(object sender, RoutedEventArgs e)
    {
        UserPasswordBox.Password = GeneratedPasswordTxt.Text;
    }

    private async void OnEncryptExecuteClicked(object sender, RoutedEventArgs e)
    {
        if (_encryptFiles.Count == 0)
        {
            string failFiles = TryFindResource("PdfMsgNoFilesEncrypt") as string ?? "Please add PDF files to encrypt.";
            MessageBox.Show(failFiles, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string userPw = UserPasswordBox.Password;

        if (string.IsNullOrEmpty(userPw))
        {
            string failPw = TryFindResource("PdfMsgSelectPassword") as string ?? "Please enter a security password to encrypt.";
            MessageBox.Show(failPw, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string destDir = EncryptDestDirTxt.Text;
        if (string.IsNullOrWhiteSpace(destDir) || !Directory.Exists(destDir))
        {
            string failDest = TryFindResource("PdfMsgSelectDest") as string ?? "Please select a destination path.";
            MessageBox.Show(failDest, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            foreach (var file in _encryptFiles)
            {
                string filename = Path.GetFileNameWithoutExtension(file);
                string destFile = Path.Combine(destDir, $"{filename}_encrypted.pdf");
                await _pdfService.EncryptAsync(file, destFile, userPw);
            }

            string successMsg = string.Format(
                TryFindResource("PdfMsgEncryptSuccessMulti") as string ?? "Successfully encrypted {0} PDF files!",
                _encryptFiles.Count
            );
            MessageBox.Show(successMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgEncryptFailed") as string ?? "Failed to encrypt PDF file: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Tab 5: Images to PDF

    private void OnImagesDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void OnImagesDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files != null)
            {
                foreach (var path in files)
                {
                    if (Directory.Exists(path))
                    {
                        try
                        {
                            var imgFiles = Directory.EnumerateFiles(path)
                                .Where(f => SupportedImageExtensions.Contains(Path.GetExtension(f)));
                            foreach (var file in imgFiles)
                            {
                                if (!_imagesToPdfFiles.Contains(file))
                                {
                                    _imagesToPdfFiles.Add(file);
                                }
                            }
                        }
                        catch { }
                    }
                    else if (File.Exists(path) && SupportedImageExtensions.Contains(Path.GetExtension(path)))
                    {
                        if (!_imagesToPdfFiles.Contains(path))
                        {
                            _imagesToPdfFiles.Add(path);
                        }
                    }
                }
                UpdateImagesList();
            }
            e.Handled = true;
        }
    }

    private void OnImagesAddClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "Image Files|*.jpg;*.jpeg;*.png;*.webp;*.heic;*.bmp;*.tiff;*.tif;*.gif;*.ico;*.tga"
        };
        if (dlg.ShowDialog() == true)
        {
            foreach (var file in dlg.FileNames)
            {
                if (!_imagesToPdfFiles.Contains(file))
                {
                    _imagesToPdfFiles.Add(file);
                }
            }
            UpdateImagesList();
        }
    }

    private void OnImagesRemoveClicked(object sender, RoutedEventArgs e)
    {
        var selectedIdx = ImagesListBox.SelectedIndex;
        if (selectedIdx >= 0 && selectedIdx < _imagesToPdfFiles.Count)
        {
            _imagesToPdfFiles.RemoveAt(selectedIdx);
            UpdateImagesList();
            if (_imagesToPdfFiles.Count > 0)
            {
                ImagesListBox.SelectedIndex = Math.Min(selectedIdx, _imagesToPdfFiles.Count - 1);
            }
        }
    }

    private void OnImagesMoveUpClicked(object sender, RoutedEventArgs e)
    {
        var idx = ImagesListBox.SelectedIndex;
        if (idx > 0 && idx < _imagesToPdfFiles.Count)
        {
            var temp = _imagesToPdfFiles[idx];
            _imagesToPdfFiles[idx] = _imagesToPdfFiles[idx - 1];
            _imagesToPdfFiles[idx - 1] = temp;
            UpdateImagesList();
            ImagesListBox.SelectedIndex = idx - 1;
        }
    }

    private void OnImagesMoveDownClicked(object sender, RoutedEventArgs e)
    {
        var idx = ImagesListBox.SelectedIndex;
        if (idx >= 0 && idx < _imagesToPdfFiles.Count - 1)
        {
            var temp = _imagesToPdfFiles[idx];
            _imagesToPdfFiles[idx] = _imagesToPdfFiles[idx + 1];
            _imagesToPdfFiles[idx + 1] = temp;
            UpdateImagesList();
            ImagesListBox.SelectedIndex = idx + 1;
        }
    }

    private void OnImagesClearClicked(object sender, RoutedEventArgs e)
    {
        _imagesToPdfFiles.Clear();
        UpdateImagesList();
    }

    private void UpdateImagesList()
    {
        ImagesListBox.Items.Clear();
        foreach (var file in _imagesToPdfFiles)
        {
            var rowGrid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100, GridUnitType.Pixel) });

            var nameText = new TextBlock
            {
                Text = Path.GetFileName(file),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = file,
                Margin = new Thickness(2)
            };
            Grid.SetColumn(nameText, 0);
            rowGrid.Children.Add(nameText);

            string sizeStr = "Unknown";
            try
            {
                var fi = new FileInfo(file);
                sizeStr = FormatSize(fi.Length);
            }
            catch { }

            var sizeText = new TextBlock
            {
                Text = sizeStr,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Right,
                Margin = new Thickness(5, 0, 10, 0),
                Opacity = 0.6
            };
            Grid.SetColumn(sizeText, 1);
            rowGrid.Children.Add(sizeText);

            ImagesListBox.Items.Add(rowGrid);
        }
        ImagesDragDropWatermark.Visibility = _imagesToPdfFiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnImagesSaveAsClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "PDF Documents|*.pdf",
            DefaultExt = "pdf"
        };
        if (dlg.ShowDialog() == true)
        {
            ImagesDestTextBox.Text = dlg.FileName;
        }
    }

    private async void OnImagesExecuteClicked(object sender, RoutedEventArgs e)
    {
        if (_imagesToPdfFiles.Count < 1)
        {
            string warnMsg = TryFindResource("PdfMsgAddImages") as string ?? "Please add at least 1 image to convert.";
            MessageBox.Show(warnMsg, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string dest = ImagesDestTextBox.Text;
        if (string.IsNullOrWhiteSpace(dest))
        {
            string saveMsg = TryFindResource("PdfMsgSelectSave") as string ?? "Please select where to save the merged PDF document.";
            MessageBox.Show(saveMsg, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            await _pdfService.ConvertImagesToPdfAsync(_imagesToPdfFiles, dest);
            string successMsg = TryFindResource("PdfMsgImagesSuccess") as string ?? "Converted to PDF successfully!";
            MessageBox.Show(successMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgImagesFailed") as string ?? "Failed to convert images to PDF: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Tab 6: Rotate PDF Pages

    private void OnRotateSourceBrowseClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            RotateSourceTxt.Text = dlg.FileName;
            RotateDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_rotated.pdf");
        }
    }

    private void OnRotateDestBrowseClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
        if (dlg.ShowDialog() == true)
        {
            RotateDestTxt.Text = dlg.FileName;
        }
    }

    private void OnRotateDrop(object sender, DragEventArgs e)
    {
        var pdf = GetFirstPdfFromDrop(e);
        if (pdf != null)
        {
            RotateSourceTxt.Text = pdf;
            RotateDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(pdf)}_rotated.pdf");
            e.Handled = true;
        }
    }

    private async void OnRotateExecuteClicked(object sender, RoutedEventArgs e)
    {
        string src = RotateSourceTxt.Text;
        string dest = RotateDestTxt.Text;
        string range = RotateRangeTxt.Text;

        if (string.IsNullOrWhiteSpace(src) || !File.Exists(src))
        {
            string failSrc = TryFindResource("PdfMsgSelectSource") as string ?? "Please select a valid source PDF file.";
            MessageBox.Show(failSrc, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(dest))
        {
            string failDest = TryFindResource("PdfMsgSelectDest") as string ?? "Please select a destination path.";
            MessageBox.Show(failDest, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        int angle = 90;
        if (RotateAngleCombo.SelectedItem is ComboBoxItem selectedItem)
        {
            if (selectedItem.Tag is int tagVal)
            {
                angle = tagVal;
            }
            else if (int.TryParse(selectedItem.Tag?.ToString(), out int parsed))
            {
                angle = parsed;
            }
        }

        try
        {
            await _pdfService.RotatePagesAsync(src, dest, (PdfRotationAngle)angle, range);
            string okMsg = TryFindResource("PdfMsgRotateSuccess") as string ?? "PDF pages rotated successfully!";
            MessageBox.Show(okMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgRotateFailed") as string ?? "Failed to rotate PDF pages: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Drag & Drop Support

    private void OnPdfDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void OnMergeListDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files != null)
            {
                foreach (var path in files)
                {
                    if (Directory.Exists(path))
                    {
                        try
                        {
                            var pdfFiles = Directory.EnumerateFiles(path)
                                .Where(f => Path.GetExtension(f).Equals(".pdf", StringComparison.OrdinalIgnoreCase));
                            foreach (var file in pdfFiles)
                            {
                                if (!_mergeFiles.Contains(file))
                                {
                                    _mergeFiles.Add(file);
                                }
                            }
                        }
                        catch { }
                    }
                    else if (File.Exists(path) && Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!_mergeFiles.Contains(path))
                        {
                            _mergeFiles.Add(path);
                        }
                    }
                }
                UpdateMergeList();
            }
            e.Handled = true;
        }
    }

    private static string? GetFirstPdfFromDrop(DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files != null)
            {
                foreach (var path in files)
                {
                    if (Directory.Exists(path))
                    {
                        try
                        {
                            var firstPdf = Directory.EnumerateFiles(path)
                                .FirstOrDefault(f => Path.GetExtension(f).Equals(".pdf", StringComparison.OrdinalIgnoreCase));
                            if (firstPdf != null)
                            {
                                return firstPdf;
                            }
                        }
                        catch { }
                    }
                    else if (File.Exists(path) && Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                    {
                        return path;
                    }
                }
            }
        }
        return null;
    }

    private void OnExtractDrop(object sender, DragEventArgs e)
    {
        var pdf = GetFirstPdfFromDrop(e);
        if (pdf != null)
        {
            ExtractSourceTxt.Text = pdf;
            ExtractDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(pdf)}_extracted.pdf");
            e.Handled = true;
        }
    }

    private void OnInsertDrop(object sender, DragEventArgs e)
    {
        var pdf = GetFirstPdfFromDrop(e);
        if (pdf != null)
        {
            InsertSourceTxt.Text = pdf;
            InsertDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(pdf)}_modified.pdf");
            e.Handled = true;
        }
    }

    private void OnEncryptContainerDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files != null)
            {
                foreach (var path in files)
                {
                    if (Directory.Exists(path))
                    {
                        try
                        {
                            var pdfFiles = Directory.EnumerateFiles(path)
                                .Where(f => Path.GetExtension(f).Equals(".pdf", StringComparison.OrdinalIgnoreCase));
                            foreach (var file in pdfFiles)
                            {
                                if (!_encryptFiles.Contains(file))
                                {
                                    _encryptFiles.Add(file);
                                }
                            }
                        }
                        catch { }
                    }
                    else if (File.Exists(path) && Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!_encryptFiles.Contains(path))
                        {
                            _encryptFiles.Add(path);
                        }
                    }
                }
                UpdateEncryptList();
            }
            e.Handled = true;
        }
    }

    #endregion

    #region Tab: Split PDF

    private void OnSplitDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            var pdf = files?.FirstOrDefault(f => Path.GetExtension(f).Equals(".pdf", StringComparison.OrdinalIgnoreCase));
            if (pdf != null)
            {
                SplitSourceTxt.Text = pdf;
                SplitDestDirTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(pdf)}_split");
            }
            e.Handled = true;
        }
    }

    private void OnSplitSourceBrowseClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            SplitSourceTxt.Text = dlg.FileName;
            SplitDestDirTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_split");
        }
    }

    private void OnSplitDestDirBrowseClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Select Destination Directory", InitialDirectory = SplitDestDirTxt.Text };
        if (dlg.ShowDialog() == true)
        {
            SplitDestDirTxt.Text = dlg.FolderName;
        }
    }

    private async void OnSplitExecuteClicked(object sender, RoutedEventArgs e)
    {
        string src = SplitSourceTxt.Text;
        string destDir = SplitDestDirTxt.Text;

        if (string.IsNullOrWhiteSpace(src) || !File.Exists(src))
        {
            string failSrc = TryFindResource("PdfMsgSelectSource") as string ?? "Please select a valid source PDF file.";
            MessageBox.Show(failSrc, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!int.TryParse(SplitPagesTxt.Text, out int pagesPerSplit) || pagesPerSplit < 1)
        {
            string invalidPages = TryFindResource("PdfMsgInvalidSplitPages") as string ?? "Please enter a valid page chunk size (1 or greater).";
            MessageBox.Show(invalidPages, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(destDir))
        {
            destDir = ThemeAndLocaleManager.DefaultOutputDir;
        }

        try
        {
            var splitFiles = await _pdfService.SplitPdfAsync(src, destDir, pagesPerSplit);
            string okMsg = TryFindResource("PdfMsgSplitSuccess") as string ?? "PDF document split successfully! Created parts: {0}";
            MessageBox.Show(string.Format(okMsg, splitFiles.Count), TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgSplitFailed") as string ?? "Failed to split PDF file: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Tab: Decrypt PDF

    private void OnDecryptDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            var pdf = files?.FirstOrDefault(f => Path.GetExtension(f).Equals(".pdf", StringComparison.OrdinalIgnoreCase));
            if (pdf != null)
            {
                DecryptSourceTxt.Text = pdf;
                DecryptDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(pdf)}_decrypted.pdf");
            }
            e.Handled = true;
        }
    }

    private void OnDecryptSourceBrowseClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            DecryptSourceTxt.Text = dlg.FileName;
            DecryptDestTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_decrypted.pdf");
        }
    }

    private void OnDecryptDestBrowseClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
        if (dlg.ShowDialog() == true)
        {
            DecryptDestTxt.Text = dlg.FileName;
        }
    }

    private async void OnDecryptExecuteClicked(object sender, RoutedEventArgs e)
    {
        string src = DecryptSourceTxt.Text;
        string dest = DecryptDestTxt.Text;
        string password = DecryptPasswordTxt.Text;

        if (string.IsNullOrWhiteSpace(src) || !File.Exists(src))
        {
            string failSrc = TryFindResource("PdfMsgSelectSource") as string ?? "Please select a valid source PDF file.";
            MessageBox.Show(failSrc, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrEmpty(password))
        {
            string failPass = TryFindResource("PdfMsgSelectPassword") as string ?? "Please enter a security password.";
            MessageBox.Show(failPass, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(dest))
        {
            string failDest = TryFindResource("PdfMsgSelectDest") as string ?? "Please select a destination path.";
            MessageBox.Show(failDest, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            await _pdfService.DecryptAsync(src, dest, password);
            string okMsg = TryFindResource("PdfMsgDecryptSuccess") as string ?? "PDF document decrypted successfully!";
            MessageBox.Show(okMsg, TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgDecryptFailed") as string ?? "Failed to decrypt PDF (incorrect password?): {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Tab: PDF to Images

    private void OnPdfToImagesDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            var pdf = files?.FirstOrDefault(f => Path.GetExtension(f).Equals(".pdf", StringComparison.OrdinalIgnoreCase));
            if (pdf != null)
            {
                PdfToImagesSourceTxt.Text = pdf;
                PdfToImagesDestDirTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(pdf)}_images");
            }
            e.Handled = true;
        }
    }

    private void OnPdfToImagesSourceBrowseClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            PdfToImagesSourceTxt.Text = dlg.FileName;
            PdfToImagesDestDirTxt.Text = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_images");
        }
    }

    private void OnPdfToImagesDestDirBrowseClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Select Destination Directory", InitialDirectory = PdfToImagesDestDirTxt.Text };
        if (dlg.ShowDialog() == true)
        {
            PdfToImagesDestDirTxt.Text = dlg.FolderName;
        }
    }

    private async void OnPdfToImagesExecuteClicked(object sender, RoutedEventArgs e)
    {
        string src = PdfToImagesSourceTxt.Text;
        string destDir = PdfToImagesDestDirTxt.Text;

        if (string.IsNullOrWhiteSpace(src) || !File.Exists(src))
        {
            string failSrc = TryFindResource("PdfMsgSelectSource") as string ?? "Please select a valid source PDF file.";
            MessageBox.Show(failSrc, TryFindResource("SidebarTitle") as string ?? "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(destDir))
        {
            destDir = ThemeAndLocaleManager.DefaultOutputDir;
        }

        var format = PdfToImagesFormatCmb.SelectedIndex switch
        {
            1 => MagickFormat.Jpg,
            2 => MagickFormat.WebP,
            _ => MagickFormat.Png
        };

        int dpi = PdfToImagesDpiCmb.SelectedIndex switch
        {
            0 => 72,
            1 => 96,
            2 => 150,
            3 => 300,
            4 => 600,
            _ => 150
        };

        try
        {
            var images = await _pdfService.ConvertPdfToImagesAsync(src, destDir, format, dpi);
            string okMsg = TryFindResource("PdfMsgToImagesSuccess") as string ?? "Images generated from PDF successfully! File count: {0}";
            MessageBox.Show(string.Format(okMsg, images.Count), TryFindResource("SidebarTitle") as string ?? "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            string failMsg = TryFindResource("PdfMsgToImagesFailed") as string ?? "Failed to convert PDF to images: {0}";
            MessageBox.Show(string.Format(failMsg, ex.Message), TryFindResource("SidebarTitle") as string ?? "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion
}

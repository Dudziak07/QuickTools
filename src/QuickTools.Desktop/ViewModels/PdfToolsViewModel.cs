using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using MagickFormat = ImageMagick.MagickFormat;
using QuickTools.Core.Abstractions;
using QuickTools.Core.Models;
using QuickTools.Desktop.Common;

namespace QuickTools.Desktop.ViewModels;

/// <summary>
/// ViewModel orchestrating all PDF manipulations, split, decrypt, conversion, and password generation.
/// </summary>
public class PdfToolsViewModel : ObservableObject
{
    private readonly IPdfService _pdfService;

    // Merge
    private string _mergeDestPath = string.Empty;
    private PdfItemViewModel? _selectedMergeFile;

    // Extract
    private string _extractSourcePath = string.Empty;
    private string _extractDestPath = string.Empty;
    private string _extractPageRange = "1-3";

    // Insert
    private string _insertSourcePath = string.Empty;
    private string _insertDestPath = string.Empty;
    private int _insertAfterPage = 1;

    // Rotate
    private string _rotateSourcePath = string.Empty;
    private string _rotateDestPath = string.Empty;
    private int _rotateAngle = 90;
    private string _rotatePageRange = "all";

    // Encrypt
    private string _encryptDestDir = string.Empty;
    private string _encryptPassword = string.Empty;
    private PdfItemViewModel? _selectedEncryptFile;

    // Decrypt
    private string _decryptSourcePath = string.Empty;
    private string _decryptDestPath = string.Empty;
    private string _decryptPassword = string.Empty;

    // Split
    private string _splitSourcePath = string.Empty;
    private string _splitDestDir = string.Empty;
    private int _splitPagesPerSplit = 1;

    // PDF to Images
    private string _pdfToImagesSourcePath = string.Empty;
    private string _pdfToImagesDestDir = string.Empty;
    private string _pdfToImagesFormat = "PNG";
    private int _pdfToImagesDpi = 150;

    // Images to PDF
    private string _imagesToPdfDestPath = string.Empty;
    private PdfItemViewModel? _selectedImagesToPdfFile;

    // Password generator
    private int _genLength = 16;
    private bool _genUpper = true;
    private bool _genLower = true;
    private bool _genDigits = true;
    private bool _genSpecial = true;
    private string _generatedPassword = string.Empty;

    public ObservableCollection<PdfItemViewModel> MergeFiles { get; } = new();
    public ObservableCollection<PdfItemViewModel> EncryptFiles { get; } = new();
    public ObservableCollection<PdfItemViewModel> ImagesToPdfFiles { get; } = new();

    #region Properties

    public string MergeDestPath { get => _mergeDestPath; set => SetProperty(ref _mergeDestPath, value); }
    public PdfItemViewModel? SelectedMergeFile { get => _selectedMergeFile; set => SetProperty(ref _selectedMergeFile, value); }

    public string ExtractSourcePath { get => _extractSourcePath; set => SetProperty(ref _extractSourcePath, value); }
    public string ExtractDestPath { get => _extractDestPath; set => SetProperty(ref _extractDestPath, value); }
    public string ExtractPageRange { get => _extractPageRange; set => SetProperty(ref _extractPageRange, value); }

    public string InsertSourcePath { get => _insertSourcePath; set => SetProperty(ref _insertSourcePath, value); }
    public string InsertDestPath { get => _insertDestPath; set => SetProperty(ref _insertDestPath, value); }
    public int InsertAfterPage { get => _insertAfterPage; set => SetProperty(ref _insertAfterPage, value); }

    public string RotateSourcePath { get => _rotateSourcePath; set => SetProperty(ref _rotateSourcePath, value); }
    public string RotateDestPath { get => _rotateDestPath; set => SetProperty(ref _rotateDestPath, value); }
    public int RotateAngle { get => _rotateAngle; set => SetProperty(ref _rotateAngle, value); }
    public string RotatePageRange { get => _rotatePageRange; set => SetProperty(ref _rotatePageRange, value); }

    public string EncryptDestDir { get => _encryptDestDir; set => SetProperty(ref _encryptDestDir, value); }
    public string EncryptPassword { get => _encryptPassword; set => SetProperty(ref _encryptPassword, value); }
    public PdfItemViewModel? SelectedEncryptFile { get => _selectedEncryptFile; set => SetProperty(ref _selectedEncryptFile, value); }

    public string DecryptSourcePath { get => _decryptSourcePath; set => SetProperty(ref _decryptSourcePath, value); }
    public string DecryptDestPath { get => _decryptDestPath; set => SetProperty(ref _decryptDestPath, value); }
    public string DecryptPassword { get => _decryptPassword; set => SetProperty(ref _decryptPassword, value); }

    public string SplitSourcePath { get => _splitSourcePath; set => SetProperty(ref _splitSourcePath, value); }
    public string SplitDestDir { get => _splitDestDir; set => SetProperty(ref _splitDestDir, value); }
    public int SplitPagesPerSplit { get => _splitPagesPerSplit; set => SetProperty(ref _splitPagesPerSplit, value); }

    public string PdfToImagesSourcePath { get => _pdfToImagesSourcePath; set => SetProperty(ref _pdfToImagesSourcePath, value); }
    public string PdfToImagesDestDir { get => _pdfToImagesDestDir; set => SetProperty(ref _pdfToImagesDestDir, value); }
    public string PdfToImagesFormat { get => _pdfToImagesFormat; set => SetProperty(ref _pdfToImagesFormat, value); }
    public int PdfToImagesDpi { get => _pdfToImagesDpi; set => SetProperty(ref _pdfToImagesDpi, value); }

    public string ImagesToPdfDestPath { get => _imagesToPdfDestPath; set => SetProperty(ref _imagesToPdfDestPath, value); }
    public PdfItemViewModel? SelectedImagesToPdfFile { get => _selectedImagesToPdfFile; set => SetProperty(ref _selectedImagesToPdfFile, value); }

    public int GenLength { get => _genLength; set => SetProperty(ref _genLength, value); }
    public bool GenUpper { get => _genUpper; set => SetProperty(ref _genUpper, value); }
    public bool GenLower { get => _genLower; set => SetProperty(ref _genLower, value); }
    public bool GenDigits { get => _genDigits; set => SetProperty(ref _genDigits, value); }
    public bool GenSpecial { get => _genSpecial; set => SetProperty(ref _genSpecial, value); }
    public string GeneratedPassword { get => _generatedPassword; set => SetProperty(ref _generatedPassword, value); }

    #endregion

    #region Commands

    // Merge
    public RelayCommand AddMergeFilesCommand { get; }
    public RelayCommand RemoveMergeFileCommand { get; }
    public RelayCommand MoveMergeUpCommand { get; }
    public RelayCommand MoveMergeDownCommand { get; }
    public RelayCommand ClearMergeCommand { get; }
    public RelayCommand BrowseMergeDestCommand { get; }
    public AsyncRelayCommand ExecuteMergeCommand { get; }

    // Extract
    public RelayCommand BrowseExtractSourceCommand { get; }
    public RelayCommand BrowseExtractDestCommand { get; }
    public AsyncRelayCommand ExecuteExtractCommand { get; }

    // Insert
    public RelayCommand BrowseInsertSourceCommand { get; }
    public RelayCommand BrowseInsertDestCommand { get; }
    public AsyncRelayCommand ExecuteInsertCommand { get; }

    // Rotate
    public RelayCommand BrowseRotateSourceCommand { get; }
    public RelayCommand BrowseRotateDestCommand { get; }
    public AsyncRelayCommand ExecuteRotateCommand { get; }

    // Encrypt
    public RelayCommand AddEncryptFilesCommand { get; }
    public RelayCommand RemoveEncryptFileCommand { get; }
    public RelayCommand ClearEncryptCommand { get; }
    public RelayCommand BrowseEncryptDestCommand { get; }
    public AsyncRelayCommand ExecuteEncryptCommand { get; }

    // Decrypt
    public RelayCommand BrowseDecryptSourceCommand { get; }
    public RelayCommand BrowseDecryptDestCommand { get; }
    public AsyncRelayCommand ExecuteDecryptCommand { get; }

    // Split
    public RelayCommand BrowseSplitSourceCommand { get; }
    public RelayCommand BrowseSplitDestCommand { get; }
    public AsyncRelayCommand ExecuteSplitCommand { get; }

    // PDF to Images
    public RelayCommand BrowsePdfToImagesSourceCommand { get; }
    public RelayCommand BrowsePdfToImagesDestCommand { get; }
    public AsyncRelayCommand ExecutePdfToImagesCommand { get; }

    // Images to PDF
    public RelayCommand AddImagesCommand { get; }
    public RelayCommand RemoveImageCommand { get; }
    public RelayCommand ClearImagesCommand { get; }
    public RelayCommand BrowseImagesDestCommand { get; }
    public AsyncRelayCommand ExecuteImagesToPdfCommand { get; }

    // Password generator
    public RelayCommand GeneratePasswordCommand { get; }
    public RelayCommand CopyPasswordCommand { get; }

    #endregion

    public PdfToolsViewModel(IPdfService pdfService)
    {
        _pdfService = pdfService ?? throw new ArgumentNullException(nameof(pdfService));

        string defaultDir = ThemeAndLocaleManager.DefaultOutputDir;
        _mergeDestPath = Path.Combine(defaultDir, "merged.pdf");
        _extractDestPath = Path.Combine(defaultDir, "extracted.pdf");
        _insertDestPath = Path.Combine(defaultDir, "modified.pdf");
        _rotateDestPath = Path.Combine(defaultDir, "rotated.pdf");
        _encryptDestDir = defaultDir;
        _decryptDestPath = Path.Combine(defaultDir, "decrypted.pdf");
        _splitDestDir = defaultDir;
        _pdfToImagesDestDir = defaultDir;
        _imagesToPdfDestPath = Path.Combine(defaultDir, "images_converted.pdf");

        // Merge Commands
        AddMergeFilesCommand = new RelayCommand(AddMergeFiles);
        RemoveMergeFileCommand = new RelayCommand(RemoveMergeFile);
        MoveMergeUpCommand = new RelayCommand(MoveMergeUp);
        MoveMergeDownCommand = new RelayCommand(MoveMergeDown);
        ClearMergeCommand = new RelayCommand(() => MergeFiles.Clear());
        BrowseMergeDestCommand = new RelayCommand(BrowseMergeDest);
        ExecuteMergeCommand = new AsyncRelayCommand(ExecuteMergeAsync);

        // Extract Commands
        BrowseExtractSourceCommand = new RelayCommand(BrowseExtractSource);
        BrowseExtractDestCommand = new RelayCommand(BrowseExtractDest);
        ExecuteExtractCommand = new AsyncRelayCommand(ExecuteExtractAsync);

        // Insert Commands
        BrowseInsertSourceCommand = new RelayCommand(BrowseInsertSource);
        BrowseInsertDestCommand = new RelayCommand(BrowseInsertDest);
        ExecuteInsertCommand = new AsyncRelayCommand(ExecuteInsertAsync);

        // Rotate Commands
        BrowseRotateSourceCommand = new RelayCommand(BrowseRotateSource);
        BrowseRotateDestCommand = new RelayCommand(BrowseRotateDest);
        ExecuteRotateCommand = new AsyncRelayCommand(ExecuteRotateAsync);

        // Encrypt Commands
        AddEncryptFilesCommand = new RelayCommand(AddEncryptFiles);
        RemoveEncryptFileCommand = new RelayCommand(RemoveEncryptFile);
        ClearEncryptCommand = new RelayCommand(() => EncryptFiles.Clear());
        BrowseEncryptDestCommand = new RelayCommand(BrowseEncryptDest);
        ExecuteEncryptCommand = new AsyncRelayCommand(ExecuteEncryptAsync);

        // Decrypt Commands
        BrowseDecryptSourceCommand = new RelayCommand(BrowseDecryptSource);
        BrowseDecryptDestCommand = new RelayCommand(BrowseDecryptDest);
        ExecuteDecryptCommand = new AsyncRelayCommand(ExecuteDecryptAsync);

        // Split Commands
        BrowseSplitSourceCommand = new RelayCommand(BrowseSplitSource);
        BrowseSplitDestCommand = new RelayCommand(BrowseSplitDest);
        ExecuteSplitCommand = new AsyncRelayCommand(ExecuteSplitAsync);

        // PDF to Images Commands
        BrowsePdfToImagesSourceCommand = new RelayCommand(BrowsePdfToImagesSource);
        BrowsePdfToImagesDestCommand = new RelayCommand(BrowsePdfToImagesDest);
        ExecutePdfToImagesCommand = new AsyncRelayCommand(ExecutePdfToImagesAsync);

        // Images to PDF Commands
        AddImagesCommand = new RelayCommand(AddImages);
        RemoveImageCommand = new RelayCommand(RemoveImage);
        ClearImagesCommand = new RelayCommand(() => ImagesToPdfFiles.Clear());
        BrowseImagesDestCommand = new RelayCommand(BrowseImagesDest);
        ExecuteImagesToPdfCommand = new AsyncRelayCommand(ExecuteImagesToPdfAsync);

        // Password Generator Commands
        GeneratePasswordCommand = new RelayCommand(GeneratePassword);
        CopyPasswordCommand = new RelayCommand(CopyPassword);

        GeneratePassword();
    }

    #region Merge Methods

    public void AddMergeFile(string file)
    {
        if (!MergeFiles.Any(f => f.FilePath.Equals(file, StringComparison.OrdinalIgnoreCase)))
            MergeFiles.Add(new PdfItemViewModel(file));
    }

    private void AddMergeFiles()
    {
        var dlg = new OpenFileDialog { Multiselect = true, Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            foreach (var f in dlg.FileNames) AddMergeFile(f);
        }
    }

    private void RemoveMergeFile()
    {
        if (SelectedMergeFile != null)
        {
            MergeFiles.Remove(SelectedMergeFile);
            SelectedMergeFile = null;
        }
    }

    private void MoveMergeUp()
    {
        if (SelectedMergeFile == null) return;
        int idx = MergeFiles.IndexOf(SelectedMergeFile);
        if (idx > 0)
        {
            MergeFiles.Move(idx, idx - 1);
        }
    }

    private void MoveMergeDown()
    {
        if (SelectedMergeFile == null) return;
        int idx = MergeFiles.IndexOf(SelectedMergeFile);
        if (idx >= 0 && idx < MergeFiles.Count - 1)
        {
            MergeFiles.Move(idx, idx + 1);
        }
    }

    private void BrowseMergeDest()
    {
        var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
        if (dlg.ShowDialog() == true) MergeDestPath = dlg.FileName;
    }

    public async Task ExecuteMergeAsync()
    {
        if (MergeFiles.Count < 2)
        {
            MessageBox.Show("Please add at least 2 PDF files to merge.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(MergeDestPath))
        {
            MessageBox.Show("Please select a destination path.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var files = MergeFiles.Select(f => f.FilePath).ToList();
            await _pdfService.MergeAsync(files, MergeDestPath);
            MessageBox.Show("PDF files merged successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to merge PDF files: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Extract Methods

    private void BrowseExtractSource()
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            ExtractSourcePath = dlg.FileName;
            ExtractDestPath = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_extracted.pdf");
        }
    }

    private void BrowseExtractDest()
    {
        var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
        if (dlg.ShowDialog() == true) ExtractDestPath = dlg.FileName;
    }

    public async Task ExecuteExtractAsync()
    {
        if (string.IsNullOrWhiteSpace(ExtractSourcePath) || !File.Exists(ExtractSourcePath))
        {
            MessageBox.Show("Please select a valid source PDF file.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(ExtractPageRange))
        {
            MessageBox.Show("Please specify the page range (e.g. 1-3, 5).", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(ExtractDestPath))
        {
            MessageBox.Show("Please select a destination path.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            await _pdfService.ExtractPagesAsync(ExtractSourcePath, ExtractDestPath, ExtractPageRange);
            MessageBox.Show("Pages extracted successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to extract pages: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Insert Methods

    private void BrowseInsertSource()
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            InsertSourcePath = dlg.FileName;
            InsertDestPath = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_modified.pdf");
        }
    }

    private void BrowseInsertDest()
    {
        var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
        if (dlg.ShowDialog() == true) InsertDestPath = dlg.FileName;
    }

    public async Task ExecuteInsertAsync()
    {
        if (string.IsNullOrWhiteSpace(InsertSourcePath) || !File.Exists(InsertSourcePath))
        {
            MessageBox.Show("Please select a valid source PDF file.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(InsertDestPath))
        {
            MessageBox.Show("Please select a destination path.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            await _pdfService.InsertBlankPageAsync(InsertSourcePath, InsertDestPath, InsertAfterPage);
            MessageBox.Show("Blank page inserted successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to insert page: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Rotate Methods

    private void BrowseRotateSource()
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            RotateSourcePath = dlg.FileName;
            RotateDestPath = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_rotated.pdf");
        }
    }

    private void BrowseRotateDest()
    {
        var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
        if (dlg.ShowDialog() == true) RotateDestPath = dlg.FileName;
    }

    public async Task ExecuteRotateAsync()
    {
        if (string.IsNullOrWhiteSpace(RotateSourcePath) || !File.Exists(RotateSourcePath))
        {
            MessageBox.Show("Please select a valid source PDF file.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(RotateDestPath))
        {
            MessageBox.Show("Please select a destination path.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var angle = (PdfRotationAngle)RotateAngle;
            await _pdfService.RotatePagesAsync(RotateSourcePath, RotateDestPath, angle, RotatePageRange);
            MessageBox.Show("Pages rotated successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to rotate pages: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Encrypt Methods

    public void AddEncryptFile(string file)
    {
        if (!EncryptFiles.Any(f => f.FilePath.Equals(file, StringComparison.OrdinalIgnoreCase)))
            EncryptFiles.Add(new PdfItemViewModel(file));
    }

    private void AddEncryptFiles()
    {
        var dlg = new OpenFileDialog { Multiselect = true, Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            foreach (var f in dlg.FileNames) AddEncryptFile(f);
        }
    }

    private void RemoveEncryptFile()
    {
        if (SelectedEncryptFile != null)
        {
            EncryptFiles.Remove(SelectedEncryptFile);
            SelectedEncryptFile = null;
        }
    }

    private void BrowseEncryptDest()
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog() == true) EncryptDestDir = dlg.FolderName;
    }

    public async Task ExecuteEncryptAsync()
    {
        if (EncryptFiles.Count == 0)
        {
            MessageBox.Show("Please add at least one PDF file to encrypt.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(EncryptPassword))
        {
            MessageBox.Show("Please enter an encryption password.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(EncryptDestDir))
        {
            MessageBox.Show("Please select a destination directory.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            foreach (var item in EncryptFiles)
            {
                string outPath = Path.Combine(EncryptDestDir, $"{Path.GetFileNameWithoutExtension(item.FilePath)}_encrypted.pdf");
                await _pdfService.EncryptAsync(item.FilePath, outPath, EncryptPassword);
            }
            MessageBox.Show("PDF files encrypted successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to encrypt files: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Decrypt Methods

    private void BrowseDecryptSource()
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            DecryptSourcePath = dlg.FileName;
            DecryptDestPath = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_decrypted.pdf");
        }
    }

    private void BrowseDecryptDest()
    {
        var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
        if (dlg.ShowDialog() == true) DecryptDestPath = dlg.FileName;
    }

    public async Task ExecuteDecryptAsync()
    {
        if (string.IsNullOrWhiteSpace(DecryptSourcePath) || !File.Exists(DecryptSourcePath))
        {
            MessageBox.Show("Please select a valid encrypted PDF file.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(DecryptPassword))
        {
            MessageBox.Show("Please enter the password.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(DecryptDestPath))
        {
            MessageBox.Show("Please select a destination path.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            await _pdfService.DecryptAsync(DecryptSourcePath, DecryptDestPath, DecryptPassword);
            MessageBox.Show("PDF document decrypted successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to decrypt PDF: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Split Methods

    private void BrowseSplitSource()
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            SplitSourcePath = dlg.FileName;
            SplitDestDir = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_split");
        }
    }

    private void BrowseSplitDest()
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog() == true) SplitDestDir = dlg.FolderName;
    }

    public async Task ExecuteSplitAsync()
    {
        if (string.IsNullOrWhiteSpace(SplitSourcePath) || !File.Exists(SplitSourcePath))
        {
            MessageBox.Show("Please select a valid PDF file to split.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (SplitPagesPerSplit < 1)
        {
            MessageBox.Show("Pages per split must be at least 1.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(SplitDestDir))
        {
            MessageBox.Show("Please select a destination directory.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var parts = await _pdfService.SplitPdfAsync(SplitSourcePath, SplitDestDir, SplitPagesPerSplit);
            MessageBox.Show($"PDF split into {parts.Count} files successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to split PDF: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region PDF to Images Methods

    private void BrowsePdfToImagesSource()
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true)
        {
            PdfToImagesSourcePath = dlg.FileName;
            PdfToImagesDestDir = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(dlg.FileName)}_images");
        }
    }

    private void BrowsePdfToImagesDest()
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog() == true) PdfToImagesDestDir = dlg.FolderName;
    }

    public async Task ExecutePdfToImagesAsync()
    {
        if (string.IsNullOrWhiteSpace(PdfToImagesSourcePath) || !File.Exists(PdfToImagesSourcePath))
        {
            MessageBox.Show("Please select a valid PDF file.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(PdfToImagesDestDir))
        {
            MessageBox.Show("Please select a destination directory.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var format = PdfToImagesFormat.ToUpperInvariant() switch
        {
            "JPG" or "JPEG" => MagickFormat.Jpg,
            "WEBP" => MagickFormat.WebP,
            _ => MagickFormat.Png
        };

        try
        {
            var images = await _pdfService.ConvertPdfToImagesAsync(PdfToImagesSourcePath, PdfToImagesDestDir, format, PdfToImagesDpi);
            MessageBox.Show($"Successfully converted {images.Count} images from PDF!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to convert PDF to images: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Images to PDF Methods

    public void AddImage(string file)
    {
        if (!ImagesToPdfFiles.Any(f => f.FilePath.Equals(file, StringComparison.OrdinalIgnoreCase)))
            ImagesToPdfFiles.Add(new PdfItemViewModel(file));
    }

    private void AddImages()
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "Image Files|*.jpg;*.jpeg;*.png;*.webp;*.heic;*.bmp;*.tiff;*.tif;*.gif;*.ico;*.tga"
        };
        if (dlg.ShowDialog() == true)
        {
            foreach (var f in dlg.FileNames) AddImage(f);
        }
    }

    private void RemoveImage()
    {
        if (SelectedImagesToPdfFile != null)
        {
            ImagesToPdfFiles.Remove(SelectedImagesToPdfFile);
            SelectedImagesToPdfFile = null;
        }
    }

    private void BrowseImagesDest()
    {
        var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
        if (dlg.ShowDialog() == true) ImagesToPdfDestPath = dlg.FileName;
    }

    public async Task ExecuteImagesToPdfAsync()
    {
        if (ImagesToPdfFiles.Count == 0)
        {
            MessageBox.Show("Please add at least one image.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(ImagesToPdfDestPath))
        {
            MessageBox.Show("Please select a destination path.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var files = ImagesToPdfFiles.Select(f => f.FilePath).ToList();
            await _pdfService.ConvertImagesToPdfAsync(files, ImagesToPdfDestPath);
            MessageBox.Show("Images converted to PDF successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to convert images to PDF: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    #endregion

    #region Password Generator Methods

    public void GeneratePassword()
    {
        const string upperChars = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lowerChars = "abcdefghijkmnpqrstuvwxyz";
        const string digitChars = "23456789";
        const string specialChars = "!@#$%^&*()_+-=[]{}|;:,.<>?";

        var sbPool = new StringBuilder();
        if (GenUpper) sbPool.Append(upperChars);
        if (GenLower) sbPool.Append(lowerChars);
        if (GenDigits) sbPool.Append(digitChars);
        if (GenSpecial) sbPool.Append(specialChars);

        string pool = sbPool.Length > 0 ? sbPool.ToString() : upperChars + lowerChars + digitChars;
        var result = new StringBuilder();

        for (int i = 0; i < GenLength; i++)
        {
            int idx = RandomNumberGenerator.GetInt32(pool.Length);
            result.Append(pool[idx]);
        }

        GeneratedPassword = result.ToString();
    }

    private void CopyPassword()
    {
        if (!string.IsNullOrEmpty(GeneratedPassword))
        {
            Clipboard.SetText(GeneratedPassword);
            MessageBox.Show("Password copied to clipboard!", "Copied", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    #endregion
}

using System;
using System.Collections.Generic;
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
    private static readonly HashSet<string> SupportedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".heic", ".bmp", ".tiff", ".tif", ".gif", ".ico", ".tga"
    };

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

    public Visibility MergeWatermarkVisibility => MergeFiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility EncryptWatermarkVisibility => EncryptFiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ImagesWatermarkVisibility => ImagesToPdfFiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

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
    public int RotateAngle
    {
        get => _rotateAngle;
        set
        {
            if (SetProperty(ref _rotateAngle, value))
                OnPropertyChanged(nameof(RotateAngleTag));
        }
    }
    public string RotateAngleTag
    {
        get => _rotateAngle.ToString();
        set
        {
            if (int.TryParse(value, out int angle))
                RotateAngle = angle;
        }
    }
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
    public int PdfToImagesDpi
    {
        get => _pdfToImagesDpi;
        set
        {
            if (SetProperty(ref _pdfToImagesDpi, value))
                OnPropertyChanged(nameof(PdfToImagesDpiTag));
        }
    }
    public string PdfToImagesDpiTag
    {
        get => _pdfToImagesDpi.ToString();
        set
        {
            if (int.TryParse(value, out int dpi))
                PdfToImagesDpi = dpi;
        }
    }

    public string ImagesToPdfDestPath { get => _imagesToPdfDestPath; set => SetProperty(ref _imagesToPdfDestPath, value); }
    public PdfItemViewModel? SelectedImagesToPdfFile { get => _selectedImagesToPdfFile; set => SetProperty(ref _selectedImagesToPdfFile, value); }

    public int GenLength
    {
        get => _genLength;
        set
        {
            if (SetProperty(ref _genLength, value))
                OnPropertyChanged(nameof(GenLengthText));
        }
    }
    public string GenLengthText => string.Format(L("PdfGenLength", "Password length: {0}"), _genLength);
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
    public RelayCommand MoveEncryptUpCommand { get; }
    public RelayCommand MoveEncryptDownCommand { get; }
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
    public RelayCommand MoveImageUpCommand { get; }
    public RelayCommand MoveImageDownCommand { get; }
    public RelayCommand ClearImagesCommand { get; }
    public RelayCommand BrowseImagesDestCommand { get; }
    public AsyncRelayCommand ExecuteImagesToPdfCommand { get; }

    // Password generator
    public RelayCommand GeneratePasswordCommand { get; }
    public RelayCommand CopyPasswordCommand { get; }
    public RelayCommand UseGeneratedPasswordCommand { get; }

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
        MoveEncryptUpCommand = new RelayCommand(() => MoveItem(EncryptFiles, SelectedEncryptFile, -1));
        MoveEncryptDownCommand = new RelayCommand(() => MoveItem(EncryptFiles, SelectedEncryptFile, 1));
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
        MoveImageUpCommand = new RelayCommand(() => MoveItem(ImagesToPdfFiles, SelectedImagesToPdfFile, -1));
        MoveImageDownCommand = new RelayCommand(() => MoveItem(ImagesToPdfFiles, SelectedImagesToPdfFile, 1));
        ClearImagesCommand = new RelayCommand(() => ImagesToPdfFiles.Clear());
        BrowseImagesDestCommand = new RelayCommand(BrowseImagesDest);
        ExecuteImagesToPdfCommand = new AsyncRelayCommand(ExecuteImagesToPdfAsync);

        // Password Generator Commands
        GeneratePasswordCommand = new RelayCommand(GeneratePassword);
        CopyPasswordCommand = new RelayCommand(CopyPassword);
        UseGeneratedPasswordCommand = new RelayCommand(UseGeneratedPassword);

        MergeFiles.CollectionChanged += (_, _) => OnPropertyChanged(nameof(MergeWatermarkVisibility));
        EncryptFiles.CollectionChanged += (_, _) => OnPropertyChanged(nameof(EncryptWatermarkVisibility));
        ImagesToPdfFiles.CollectionChanged += (_, _) => OnPropertyChanged(nameof(ImagesWatermarkVisibility));

        GeneratePassword();
    }

    public void RefreshLocalization() => OnPropertyChanged(nameof(GenLengthText));

    private static string L(string key, string fallback)
        => Application.Current?.TryFindResource(key) as string ?? fallback;

    private static void ShowWarning(string key, string fallback)
        => MessageBox.Show(L(key, fallback), L("MsgWarning", "Warning"), MessageBoxButton.OK, MessageBoxImage.Warning);

    private static void ShowSuccess(string message)
        => MessageBox.Show(message, L("SidebarTitle", "QuickTools"), MessageBoxButton.OK, MessageBoxImage.Information);

    private static void ShowError(string key, string fallbackFormat, Exception ex)
        => MessageBox.Show(string.Format(L(key, fallbackFormat), ex.Message), L("SidebarTitle", "QuickTools"), MessageBoxButton.OK, MessageBoxImage.Error);

    private static void MoveItem(ObservableCollection<PdfItemViewModel> collection, PdfItemViewModel? selected, int delta)
    {
        if (selected == null) return;
        int idx = collection.IndexOf(selected);
        int targetIdx = idx + delta;
        if (idx >= 0 && targetIdx >= 0 && targetIdx < collection.Count)
            collection.Move(idx, targetIdx);
    }

    private static void AddPathsMatching(IEnumerable<string> droppedPaths, Func<string, bool> isMatch, Action<string> addAction)
    {
        foreach (var path in droppedPaths)
        {
            if (Directory.Exists(path))
            {
                foreach (var file in Directory.GetFiles(path, "*.*", SearchOption.AllDirectories))
                {
                    if (isMatch(file)) addAction(file);
                }
            }
            else if (File.Exists(path) && isMatch(path))
            {
                addAction(path);
            }
        }
    }

    private static bool IsPdfFile(string path) => path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);

    private static bool IsImageFile(string path) => SupportedImageExtensions.Contains(Path.GetExtension(path));

    #region Merge Methods

    public void AddMergeFile(string file)
    {
        if (!MergeFiles.Any(f => f.FilePath.Equals(file, StringComparison.OrdinalIgnoreCase)))
            MergeFiles.Add(new PdfItemViewModel(file));
    }

    public void AddMergePaths(IEnumerable<string> paths) => AddPathsMatching(paths, IsPdfFile, AddMergeFile);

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
            int idx = MergeFiles.IndexOf(SelectedMergeFile);
            MergeFiles.Remove(SelectedMergeFile);
            SelectedMergeFile = MergeFiles.Count > 0 ? MergeFiles[Math.Min(idx, MergeFiles.Count - 1)] : null;
        }
    }

    private void MoveMergeUp() => MoveItem(MergeFiles, SelectedMergeFile, -1);

    private void MoveMergeDown() => MoveItem(MergeFiles, SelectedMergeFile, 1);

    private void BrowseMergeDest()
    {
        var dlg = new SaveFileDialog { Filter = "PDF Documents|*.pdf", DefaultExt = "pdf" };
        if (dlg.ShowDialog() == true) MergeDestPath = dlg.FileName;
    }

    public async Task ExecuteMergeAsync()
    {
        if (MergeFiles.Count < 2)
        {
            ShowWarning("PdfMsgAddMerge", "Please add at least 2 PDF files to merge.");
            return;
        }
        if (string.IsNullOrWhiteSpace(MergeDestPath))
        {
            ShowWarning("PdfMsgSelectSave", "Please select a destination path.");
            return;
        }

        try
        {
            var files = MergeFiles.Select(f => f.FilePath).ToList();
            await _pdfService.MergeAsync(files, MergeDestPath);
            ShowSuccess(L("PdfMsgMergeSuccess", "PDF files merged successfully!"));
        }
        catch (Exception ex)
        {
            ShowError("PdfMsgMergeFailed", "Failed to merge PDF files: {0}", ex);
        }
    }

    #endregion

    #region Extract Methods

    public void SetExtractSource(string path)
    {
        ExtractSourcePath = path;
        ExtractDestPath = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(path)}_extracted.pdf");
    }

    private void BrowseExtractSource()
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true) SetExtractSource(dlg.FileName);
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
            ShowWarning("PdfMsgSelectSource", "Please select a valid source PDF file.");
            return;
        }
        if (string.IsNullOrWhiteSpace(ExtractPageRange))
        {
            ShowWarning("PdfMsgSelectRange", "Please specify the page range (e.g. 1-3, 5).");
            return;
        }
        if (string.IsNullOrWhiteSpace(ExtractDestPath))
        {
            ShowWarning("PdfMsgSelectDest", "Please select a destination path.");
            return;
        }

        try
        {
            await _pdfService.ExtractPagesAsync(ExtractSourcePath, ExtractDestPath, ExtractPageRange);
            ShowSuccess(L("PdfMsgExtractSuccess", "Pages extracted successfully!"));
        }
        catch (Exception ex)
        {
            ShowError("PdfMsgExtractFailed", "Failed to extract pages: {0}", ex);
        }
    }

    #endregion

    #region Insert Methods

    public void SetInsertSource(string path)
    {
        InsertSourcePath = path;
        InsertDestPath = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(path)}_modified.pdf");
    }

    private void BrowseInsertSource()
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true) SetInsertSource(dlg.FileName);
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
            ShowWarning("PdfMsgSelectSource", "Please select a valid source PDF file.");
            return;
        }
        if (InsertAfterPage < 0)
        {
            ShowWarning("PdfMsgInvalidPageNum", "Please enter a valid page number (0 or greater).");
            return;
        }
        if (string.IsNullOrWhiteSpace(InsertDestPath))
        {
            ShowWarning("PdfMsgSelectDest", "Please select a destination path.");
            return;
        }

        try
        {
            await _pdfService.InsertBlankPageAsync(InsertSourcePath, InsertDestPath, InsertAfterPage);
            ShowSuccess(L("PdfMsgInsertSuccess", "Blank page inserted successfully!"));
        }
        catch (Exception ex)
        {
            ShowError("PdfMsgInsertFailed", "Failed to insert page: {0}", ex);
        }
    }

    #endregion

    #region Rotate Methods

    public void SetRotateSource(string path)
    {
        RotateSourcePath = path;
        RotateDestPath = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(path)}_rotated.pdf");
    }

    private void BrowseRotateSource()
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true) SetRotateSource(dlg.FileName);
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
            ShowWarning("PdfMsgSelectSource", "Please select a valid source PDF file.");
            return;
        }
        if (string.IsNullOrWhiteSpace(RotateDestPath))
        {
            ShowWarning("PdfMsgSelectDest", "Please select a destination path.");
            return;
        }

        try
        {
            var angle = (PdfRotationAngle)RotateAngle;
            string range = string.Equals(RotatePageRange?.Trim(), "wszystkie", StringComparison.OrdinalIgnoreCase)
                ? "all"
                : RotatePageRange ?? "all";
            await _pdfService.RotatePagesAsync(RotateSourcePath, RotateDestPath, angle, range);
            ShowSuccess(L("PdfMsgRotateSuccess", "PDF pages rotated successfully!"));
        }
        catch (Exception ex)
        {
            ShowError("PdfMsgRotateFailed", "Failed to rotate PDF pages: {0}", ex);
        }
    }

    #endregion

    #region Encrypt Methods

    public void AddEncryptFile(string file)
    {
        if (!EncryptFiles.Any(f => f.FilePath.Equals(file, StringComparison.OrdinalIgnoreCase)))
            EncryptFiles.Add(new PdfItemViewModel(file));
    }

    public void AddEncryptPaths(IEnumerable<string> paths) => AddPathsMatching(paths, IsPdfFile, AddEncryptFile);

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
            int idx = EncryptFiles.IndexOf(SelectedEncryptFile);
            EncryptFiles.Remove(SelectedEncryptFile);
            SelectedEncryptFile = EncryptFiles.Count > 0 ? EncryptFiles[Math.Min(idx, EncryptFiles.Count - 1)] : null;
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
            ShowWarning("PdfMsgNoFilesEncrypt", "Please add at least one PDF file to encrypt.");
            return;
        }
        if (string.IsNullOrWhiteSpace(EncryptPassword))
        {
            ShowWarning("PdfMsgSelectPassword", "Please enter an encryption password.");
            return;
        }
        if (string.IsNullOrWhiteSpace(EncryptDestDir))
        {
            ShowWarning("PdfMsgSelectDest", "Please select a destination directory.");
            return;
        }

        try
        {
            foreach (var item in EncryptFiles)
            {
                string outPath = Path.Combine(EncryptDestDir, $"{Path.GetFileNameWithoutExtension(item.FilePath)}_encrypted.pdf");
                await _pdfService.EncryptAsync(item.FilePath, outPath, EncryptPassword);
            }
            ShowSuccess(string.Format(L("PdfMsgEncryptSuccessMulti", "Successfully encrypted {0} PDF files!"), EncryptFiles.Count));
        }
        catch (Exception ex)
        {
            ShowError("PdfMsgEncryptFailed", "Failed to encrypt PDF file: {0}", ex);
        }
    }

    #endregion

    #region Decrypt Methods

    public void SetDecryptSource(string path)
    {
        DecryptSourcePath = path;
        DecryptDestPath = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(path)}_decrypted.pdf");
    }

    private void BrowseDecryptSource()
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true) SetDecryptSource(dlg.FileName);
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
            ShowWarning("PdfMsgSelectSource", "Please select a valid encrypted PDF file.");
            return;
        }
        if (string.IsNullOrWhiteSpace(DecryptPassword))
        {
            ShowWarning("PdfMsgSelectPassword", "Please enter the password.");
            return;
        }
        if (string.IsNullOrWhiteSpace(DecryptDestPath))
        {
            ShowWarning("PdfMsgSelectDest", "Please select a destination path.");
            return;
        }

        try
        {
            await _pdfService.DecryptAsync(DecryptSourcePath, DecryptDestPath, DecryptPassword);
            ShowSuccess(L("PdfMsgDecryptSuccess", "PDF document decrypted successfully!"));
        }
        catch (Exception ex)
        {
            ShowError("PdfMsgDecryptFailed", "Failed to decrypt PDF: {0}", ex);
        }
    }

    #endregion

    #region Split Methods

    public void SetSplitSource(string path)
    {
        SplitSourcePath = path;
        SplitDestDir = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(path)}_split");
    }

    private void BrowseSplitSource()
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true) SetSplitSource(dlg.FileName);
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
            ShowWarning("PdfMsgSelectSource", "Please select a valid PDF file to split.");
            return;
        }
        if (SplitPagesPerSplit < 1)
        {
            ShowWarning("PdfMsgInvalidSplitPages", "Pages per split must be at least 1.");
            return;
        }
        if (string.IsNullOrWhiteSpace(SplitDestDir))
        {
            ShowWarning("PdfMsgSelectDest", "Please select a destination directory.");
            return;
        }

        try
        {
            var parts = await _pdfService.SplitPdfAsync(SplitSourcePath, SplitDestDir, SplitPagesPerSplit);
            ShowSuccess(string.Format(L("PdfMsgSplitSuccess", "PDF split into {0} files successfully!"), parts.Count));
        }
        catch (Exception ex)
        {
            ShowError("PdfMsgSplitFailed", "Failed to split PDF: {0}", ex);
        }
    }

    #endregion

    #region PDF to Images Methods

    public void SetPdfToImagesSource(string path)
    {
        PdfToImagesSourcePath = path;
        PdfToImagesDestDir = Path.Combine(ThemeAndLocaleManager.DefaultOutputDir, $"{Path.GetFileNameWithoutExtension(path)}_images");
    }

    private void BrowsePdfToImagesSource()
    {
        var dlg = new OpenFileDialog { Filter = "PDF Documents|*.pdf" };
        if (dlg.ShowDialog() == true) SetPdfToImagesSource(dlg.FileName);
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
            ShowWarning("PdfMsgSelectSource", "Please select a valid PDF file.");
            return;
        }
        if (string.IsNullOrWhiteSpace(PdfToImagesDestDir))
        {
            ShowWarning("PdfMsgSelectDest", "Please select a destination directory.");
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
            ShowSuccess(string.Format(L("PdfMsgToImagesSuccess", "Successfully converted {0} images from PDF!"), images.Count));
        }
        catch (Exception ex)
        {
            ShowError("PdfMsgToImagesFailed", "Failed to convert PDF to images: {0}", ex);
        }
    }

    #endregion

    #region Images to PDF Methods

    public void AddImage(string file)
    {
        if (!ImagesToPdfFiles.Any(f => f.FilePath.Equals(file, StringComparison.OrdinalIgnoreCase)))
            ImagesToPdfFiles.Add(new PdfItemViewModel(file));
    }

    public void AddImagePaths(IEnumerable<string> paths) => AddPathsMatching(paths, IsImageFile, AddImage);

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
            int idx = ImagesToPdfFiles.IndexOf(SelectedImagesToPdfFile);
            ImagesToPdfFiles.Remove(SelectedImagesToPdfFile);
            SelectedImagesToPdfFile = ImagesToPdfFiles.Count > 0 ? ImagesToPdfFiles[Math.Min(idx, ImagesToPdfFiles.Count - 1)] : null;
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
            ShowWarning("PdfMsgAddImages", "Please add at least one image.");
            return;
        }
        if (string.IsNullOrWhiteSpace(ImagesToPdfDestPath))
        {
            ShowWarning("PdfMsgSelectSave", "Please select a destination path.");
            return;
        }

        try
        {
            var files = ImagesToPdfFiles.Select(f => f.FilePath).ToList();
            await _pdfService.ConvertImagesToPdfAsync(files, ImagesToPdfDestPath);
            ShowSuccess(L("PdfMsgImagesSuccess", "Images converted to PDF successfully!"));
        }
        catch (Exception ex)
        {
            ShowError("PdfMsgImagesFailed", "Failed to convert images to PDF: {0}", ex);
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
            ShowSuccess(L("PdfMsgCopied", "Password copied to clipboard!"));
        }
    }

    private void UseGeneratedPassword()
    {
        if (!string.IsNullOrEmpty(GeneratedPassword))
        {
            EncryptPassword = GeneratedPassword;
        }
    }

    #endregion
}

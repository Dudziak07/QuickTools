using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace ImageConverter;

/// <summary>
/// Manages application-wide theme (Dark/Light) and language localization (English/Polish) dynamically using WPF DynamicResources.
/// </summary>
public static class ThemeAndLocaleManager
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private static readonly string SettingsFolder = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QuickTools"
    );
    private static readonly string SettingsFile = System.IO.Path.Combine(SettingsFolder, "settings.json");

    public static string Theme { get; set; } = "System"; // "System", "Dark", "Light"
    public static string Language { get; set; } = "System"; // "System", "pl", "en"
    public static string DefaultOutputDir { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

    public static event Action? ResourceChanged;

    public class AppSettingsModel
    {
        public string Theme { get; set; } = "System";
        public string Language { get; set; } = "System";
        public string? DefaultOutputDir { get; set; }
    }

    public static void Initialize()
    {
        LoadSettings();
        ApplyThemeAndLanguage();
    }

    public static void LoadSettings()
    {
        try
        {
            if (System.IO.File.Exists(SettingsFile))
            {
                string json = System.IO.File.ReadAllText(SettingsFile);
                var model = System.Text.Json.JsonSerializer.Deserialize<AppSettingsModel>(json);
                if (model != null)
                {
                    Theme = model.Theme ?? "System";
                    Language = model.Language ?? "System";
                    DefaultOutputDir = model.DefaultOutputDir ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                }
            }
        }
        catch { }
    }

    public static void SaveSettings()
    {
        try
        {
            if (!System.IO.Directory.Exists(SettingsFolder))
            {
                System.IO.Directory.CreateDirectory(SettingsFolder);
            }
            var model = new AppSettingsModel 
            { 
                Theme = Theme, 
                Language = Language, 
                DefaultOutputDir = DefaultOutputDir 
            };
            string json = System.Text.Json.JsonSerializer.Serialize(model, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            System.IO.File.WriteAllText(SettingsFile, json);
        }
        catch { }
    }

    public static void ApplyThemeAndLanguage()
    {
        // 1. Determine active theme (Dark vs Light)
        bool isLight = false;
        if (Theme.Equals("System", StringComparison.OrdinalIgnoreCase))
        {
            isLight = IsSystemLightTheme();
        }
        else if (Theme.Equals("Light", StringComparison.OrdinalIgnoreCase))
        {
            isLight = true;
        }

        // 2. Determine active language
        string activeLang = "en";
        if (Language.Equals("System", StringComparison.OrdinalIgnoreCase))
        {
            var localeName = CultureInfo.CurrentUICulture.Name;
            if (localeName.StartsWith("pl", StringComparison.OrdinalIgnoreCase))
            {
                activeLang = "pl";
            }
        }
        else
        {
            activeLang = Language.ToLowerInvariant();
        }

        var resources = Application.Current.Resources;
        resources.Clear();

        ApplyThemeResources(resources, isLight);
        ApplyLanguageResources(resources, activeLang);

        ResourceChanged?.Invoke();
    }

    private static bool IsSystemLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            if (key != null)
            {
                var value = key.GetValue("AppsUseLightTheme");
                if (value is int i)
                {
                    return i != 0;
                }
            }
        }
        catch { }
        return false;
    }

    private static void ApplyThemeResources(ResourceDictionary dict, bool isLight)
    {
        if (isLight)
        {
            // Light Theme colors
            dict["WindowBgBrush"] = new SolidColorBrush(Color.FromRgb(240, 242, 245));
            dict["SidebarBgBrush"] = new SolidColorBrush(Color.FromRgb(228, 230, 235));
            dict["CardBgBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            dict["InputBgBrush"] = new SolidColorBrush(Color.FromRgb(240, 242, 245));
            dict["TextWhiteBrush"] = new SolidColorBrush(Color.FromRgb(28, 30, 33)); // dark grey/black
            dict["TextGreyBrush"] = new SolidColorBrush(Color.FromRgb(96, 103, 112));
            dict["BorderBrush"] = new SolidColorBrush(Color.FromRgb(204, 208, 213));
            dict["AccentBrush"] = new SolidColorBrush(Color.FromRgb(0, 126, 133)); // slightly darker teal for contrast on light background
            dict["AccentHoverBrush"] = new SolidColorBrush(Color.FromRgb(0, 162, 172));
            
            dict["ButtonBgBrush"] = new SolidColorBrush(Color.FromRgb(228, 230, 235));
            dict["ButtonHoverBgBrush"] = new SolidColorBrush(Color.FromRgb(216, 218, 223));
            dict["ButtonTextBrush"] = new SolidColorBrush(Color.FromRgb(28, 30, 33));

            dict["ButtonRedBgBrush"] = new SolidColorBrush(Color.FromRgb(254, 226, 226));
            dict["ButtonRedHoverBgBrush"] = new SolidColorBrush(Color.FromRgb(252, 165, 165));
            dict["ButtonRedTextBrush"] = new SolidColorBrush(Color.FromRgb(153, 27, 27));

            dict["ButtonGreyBgBrush"] = new SolidColorBrush(Color.FromRgb(209, 213, 219));
            dict["ButtonGreyHoverBgBrush"] = new SolidColorBrush(Color.FromRgb(156, 163, 175));
            dict["ButtonGreyTextBrush"] = new SolidColorBrush(Color.FromRgb(55, 65, 81));

            dict["SuccessTextBrush"] = new SolidColorBrush(Color.FromRgb(21, 128, 61));
            dict["WarningTextBrush"] = new SolidColorBrush(Color.FromRgb(180, 110, 0));
            dict["FailedTextBrush"] = new SolidColorBrush(Color.FromRgb(185, 28, 28));
        }
        else
        {
            // Dark Theme colors
            dict["WindowBgBrush"] = new SolidColorBrush(Color.FromRgb(18, 18, 18));
            dict["SidebarBgBrush"] = new SolidColorBrush(Color.FromRgb(25, 25, 25));
            dict["CardBgBrush"] = new SolidColorBrush(Color.FromRgb(29, 29, 29));
            dict["InputBgBrush"] = new SolidColorBrush(Color.FromRgb(18, 18, 18));
            dict["TextWhiteBrush"] = new SolidColorBrush(Color.FromRgb(245, 245, 245));
            dict["TextGreyBrush"] = new SolidColorBrush(Color.FromRgb(150, 150, 150));
            dict["BorderBrush"] = new SolidColorBrush(Color.FromRgb(45, 45, 48));
            dict["AccentBrush"] = new SolidColorBrush(Color.FromRgb(0, 173, 181));
            dict["AccentHoverBrush"] = new SolidColorBrush(Color.FromRgb(0, 210, 220));

            dict["ButtonBgBrush"] = new SolidColorBrush(Color.FromRgb(50, 50, 50));
            dict["ButtonHoverBgBrush"] = new SolidColorBrush(Color.FromRgb(70, 70, 70));
            dict["ButtonTextBrush"] = new SolidColorBrush(Color.FromRgb(245, 245, 245));

            dict["ButtonRedBgBrush"] = new SolidColorBrush(Color.FromRgb(80, 40, 40));
            dict["ButtonRedHoverBgBrush"] = new SolidColorBrush(Color.FromRgb(100, 50, 50));
            dict["ButtonRedTextBrush"] = new SolidColorBrush(Color.FromRgb(245, 245, 245));

            dict["ButtonGreyBgBrush"] = new SolidColorBrush(Color.FromRgb(80, 80, 80));
            dict["ButtonGreyHoverBgBrush"] = new SolidColorBrush(Color.FromRgb(100, 100, 100));
            dict["ButtonGreyTextBrush"] = new SolidColorBrush(Color.FromRgb(245, 245, 245));

            dict["SuccessTextBrush"] = new SolidColorBrush(Color.FromRgb(0, 200, 80));
            dict["WarningTextBrush"] = new SolidColorBrush(Color.FromRgb(255, 180, 0));
            dict["FailedTextBrush"] = new SolidColorBrush(Color.FromRgb(220, 50, 50));
        }
    }

    private static void ApplyLanguageResources(ResourceDictionary dict, string lang)
    {
        if (lang.Equals("pl", StringComparison.OrdinalIgnoreCase))
        {
            // Polish translations
            dict["SidebarTitle"] = "QUICKTOOLS";
            dict["SidebarSubtitle"] = "Przybornik Narzędzi";
            dict["NavImages"] = "Konwerter Obrazów";
            dict["NavPdf"] = "Narzędzia PDF";
            dict["NavSettings"] = "Ustawienia";

            // Image Converter View
            dict["ImgTitle"] = "KONWERTER OBRAZÓW";
            dict["ImgSubtitle"] = "Wielowątkowy silnik masowej konwersji formatów.";
            dict["AddFiles"] = "Dodaj pliki...";
            dict["AddFolder"] = "Dodaj folder...";
            dict["ClearList"] = "Wyczyść listę";
            dict["SelectedCount"] = "Wybrane pliki: {0}";
            dict["FormatHeader"] = "FORMAT DOCELOWY";
            dict["DestHeader"] = "KATALOG DOCELOWY";
            dict["SaveSource"] = "Zapisz w katalogu źródłowym";
            dict["SaveCustom"] = "Zapisz w wybranym katalogu...";
            dict["BrowseFolder"] = "...";
            dict["ConvertBtn"] = "KONWERTUJ OBRAZY";
            dict["OpenLog"] = "Otwórz dziennik błędów";
            dict["ProgressIdle"] = "Postęp całkowity: Oczekiwanie";
            dict["ProgressOverall"] = "Postęp całkowity: {0}% ({1}/{2})";
            dict["StatusPending"] = "Oczekuje";
            dict["StatusProcessing"] = "Konwersja";
            dict["StatusCompleted"] = "Ukończono";
            dict["StatusFailed"] = "Błąd";
            dict["MsgSuccess"] = "Konwersja ukończona pomyślnie!";
            dict["MsgFailed"] = "Wystąpiły błędy podczas konwersji.";
            dict["MsgWarning"] = "Ostrzeżenie";
            dict["MsgSelectDest"] = "Proszę wybrać folder docelowy.";
            dict["MsgReadFolderError"] = "Nie udało się odczytać plików z folderu: {0}";
            dict["MsgWriteLogError"] = "Nie udało się zapisać do pliku dziennika błędów: {0}";
            dict["MsgOpenLogError"] = "Nie udało się otworzyć pliku dziennika błędów: {0}";
            dict["MsgBatchComplete"] = "Masowa konwersja zakończona!\n\nSukces: {0}\nBłędy: {1}\nŁącznie: {2}";

            // PDF Tools View
            dict["PdfTitle"] = "NARZĘDZIA PDF";
            dict["PdfSubtitle"] = "Łączenie dokumentów, wycinanie stron, wstawianie pustych stron oraz zabezpieczanie hasłem.";
            dict["TabMerge"] = "Połącz PDF";
            dict["TabExtract"] = "Wyodrębnij Strony";
            dict["TabInsert"] = "Wstaw Stronę";
            dict["TabEncrypt"] = "Szyfruj PDF";
            dict["PdfMergeDest"] = "ZAPISZ POŁĄCZONY PDF DO";
            dict["PdfMergeBtn"] = "POŁĄCZ DOKUMENTY PDF";
            dict["PdfMergeAdd"] = "Dodaj PDF...";
            dict["PdfMergeRemove"] = "Usuń";
            dict["PdfMergeUp"] = "W górę";
            dict["PdfMergeDown"] = "W dół";
            dict["PdfMergeClear"] = "Wyczyść wszystko";
            dict["PdfMergeSaveAs"] = "Zapisz jako...";
            dict["PdfExtractSource"] = "ŹRÓDŁOWY DOKUMENT PDF";
            dict["PdfExtractRange"] = "STRONY DO ZOSTAWIENIA (np. 1-4, 6, 8-10)";
            dict["PdfExtractDest"] = "ZAPISZ WYODRĘBNIONY PDF DO";
            dict["PdfExtractBtn"] = "WYODRĘBNIJ STRONY";
            dict["PdfInsertSource"] = "ŹRÓDŁOWY DOKUMENT PDF";
            dict["PdfInsertAfter"] = "WSTAW PUSTĄ STRONĘ PO STRONIE (0 dla początku)";
            dict["PdfInsertDest"] = "ZAPISZ WYJŚCIOWY PDF DO";
            dict["PdfInsertBtn"] = "WSTAW PUSTĄ STRONĘ";
            dict["PdfEncryptSource"] = "ŹRÓDŁOWY DOKUMENT PDF";
            dict["PdfEncryptUser"] = "HASŁO ZABEZPIECZAJĄCE (wymagane do otwarcia PDF)";
            dict["PdfEncryptDest"] = "ZAPISZ ZASZYFROWANY PDF DO";
            dict["PdfEncryptBtn"] = "SZYFRUJ PDF";

            dict["PdfMsgAddMerge"] = "Proszę dodać co najmniej 2 pliki PDF do połączenia.";
            dict["PdfMsgSelectSave"] = "Proszę wybrać miejsce zapisu wyjściowego pliku PDF.";
            dict["PdfMsgMergeSuccess"] = "Pliki PDF zostały pomyślnie połączone!";
            dict["PdfMsgMergeFailed"] = "Błąd łączenia plików PDF: {0}";
            dict["PdfMsgSelectSource"] = "Proszę wybrać poprawny źródłowy plik PDF.";
            dict["PdfMsgSelectRange"] = "Proszę podać zakres stron do wyodrębnienia (np. 1-3, 5).";
            dict["PdfMsgSelectDest"] = "Proszę wybrać ścieżkę zapisu.";
            dict["PdfMsgExtractSuccess"] = "Strony zostały pomyślnie wyodrębnione!";
            dict["PdfMsgExtractFailed"] = "Błąd wyodrębniania stron: {0}";
            dict["PdfMsgInsertSuccess"] = "Pusta strona została pomyślnie wstawiona!";
            dict["PdfMsgInsertFailed"] = "Błąd wstawiania strony: {0}";
            dict["PdfMsgSelectPassword"] = "Proszę podać hasło zabezpieczające.";
            dict["PdfMsgEncryptSuccess"] = "Plik PDF został pomyślnie zaszyfrowany!";
            dict["PdfMsgEncryptFailed"] = "Błąd szykowania pliku PDF: {0}";
            dict["PdfMsgInvalidPageNum"] = "Proszę podać poprawny numer strony (0 lub większy).";

            // Images to PDF View
            dict["TabImagesToPdf"] = "Obrazy na PDF";
            dict["PdfImagesToPdfDest"] = "ZAPISZ PDF DO";
            dict["PdfImagesToPdfBtn"] = "KONWERTUJ OBRAZY NA PDF";
            dict["PdfImagesToAdd"] = "Dodaj obrazy...";
            dict["PdfImagesToRemove"] = "Usuń";
            dict["PdfImagesToUp"] = "W górę";
            dict["PdfImagesToDown"] = "W dół";
            dict["PdfImagesToClear"] = "Wyczyść wszystko";
            dict["PdfMsgAddImages"] = "Proszę dodać co najmniej 1 obraz do konwersji.";
            dict["PdfMsgImagesSuccess"] = "Konwersja na PDF zakończona pomyślnie!";
            dict["PdfMsgImagesFailed"] = "Błąd konwersji obrazów na PDF: {0}";
            dict["DragDropPrompt"] = "Przeciągnij i upuść pliki tutaj";

            // Rotate PDF View
            dict["TabRotatePdf"] = "Obróć PDF";
            dict["PdfRotateSource"] = "ŹRÓDŁOWY DOKUMENT PDF";
            dict["PdfRotateAngle"] = "KĄT OBROTU";
            dict["PdfRotateRange"] = "STRONY DO OBRÓCENIA (np. 1-4, 'wszystkie' dla wszystkich)";
            dict["PdfRotateDest"] = "ZAPISZ OBRÓCONY PDF DO";
            dict["PdfRotateBtn"] = "OBRÓĆ STRONY PDF";
            dict["PdfAngle90"] = "90° W prawo";
            dict["PdfAngle180"] = "180°";
            dict["PdfAngle270"] = "270° W prawo (90° W lewo)";
            dict["PdfMsgRotateSuccess"] = "Strony PDF zostały pomyślnie obrócone!";
            dict["PdfMsgRotateFailed"] = "Błąd obracania stron PDF: {0}";

            // Password Generator & Multi-encrypt
            dict["PdfEncryptDestDir"] = "KATALOG DOCELOWY ZAPISU";
            dict["PdfEncryptBtnMulti"] = "SZYFRUJ PLIKI PDF";
            dict["PdfGeneratorTitle"] = "GENERATOR BEZPIECZNYCH HASEŁ";
            dict["PdfGenLength"] = "Długość hasła: {0}";
            dict["PdfGenUpper"] = "Wielkie litery (A-Z)";
            dict["PdfGenLower"] = "Małe litery (a-z)";
            dict["PdfGenNumbers"] = "Cyfry (0-9)";
            dict["PdfGenSymbols"] = "Znaki specjalne (!@#...)";
            dict["PdfGenBtn"] = "Generuj";
            dict["PdfGenCopy"] = "Kopiuj";
            dict["PdfGenApplyUser"] = "Użyj jako Hasło";
            dict["PdfMsgEncryptSuccessMulti"] = "Pomyślnie zaszyfrowano {0} plików PDF!";
            dict["PdfMsgNoFilesEncrypt"] = "Proszę dodać pliki PDF do zaszyfrowania.";
            dict["PdfMsgCopied"] = "Hasło zostało skopiowane do schowka!";

            // Settings View
            dict["SettingsTitle"] = "USTAWIENIA";
            dict["SettingsSubtitle"] = "Skonfiguruj motyw kolorystyczny oraz język interfejsu aplikacji.";
            dict["SettingsThemeLabel"] = "MOTYW KOLORYSTYCZNY";
            dict["SettingsLanguageLabel"] = "JĘZYK INTERFEJSU";
            dict["SettingsSaveBtn"] = "ZAPISZ USTAWIENIA";
            dict["SettingsSavedMsg"] = "Ustawienia zostały zapisane!";
            dict["ThemeSystem"] = "Systemowy";
            dict["ThemeDark"] = "Ciemny";
            dict["ThemeLight"] = "Jasny";
            dict["LangSystem"] = "Systemowy";
            dict["LangPolish"] = "Polski";
            dict["LangEnglish"] = "Angielski";
            dict["SettingsDefaultDirLabel"] = "DOMYŚLNY KATALOG ZAPISU";

            // Compressor View
            dict["NavCompress"] = "Kompresor";
            dict["CompTitle"] = "KOMPRESOR PLIKÓW";
            dict["CompSubtitle"] = "Bezstratna kompresja obrazów oraz dokumentów PDF w celu zmniejszenia ich wagi.";
            dict["TabCompImages"] = "Kompresuj Obrazy";
            dict["TabCompPdf"] = "Kompresuj PDF";
            dict["CompBtnImages"] = "KOMPRESUJ OBRAZY";
            dict["CompBtnPdf"] = "KOMPRESUJ DOKUMENTY PDF";
            dict["CompMsgAddImages"] = "Proszę dodać obrazy do skompresowania.";
            dict["CompMsgAddPdf"] = "Proszę dodać pliki PDF do skompresowania.";
            dict["CompMsgSuccessImages"] = "Pomyślnie skompresowano {0} obrazów!";
            dict["CompMsgSuccessPdf"] = "Pomyślnie skompresowano {0} plików PDF!";
            dict["CompMsgFailed"] = "Błąd kompresji: {0}";
            dict["CompHeaderOptions"] = "OPCJE KOMPRESJI BEZSTRATNEJ";
            dict["CompHeaderDest"] = "KATALOG DOCELOWY ZAPISU";
            dict["CompLabelStrip"] = "Usuń metadane (EXIF, IPTC, komentarze) - zalecane";
            dict["CompInfoLossless"] = "Wszystkie operacje wykonywane są bezstratnie z zachowaniem oryginalnej jakości. Pliki PDF są optymalizowane wewnętrznie, a obrazy re-kodowane (PNG lvl 9, JPEG Huffman + progresywność, WebP lossless). Narzędzie gwarantuje, że rozmiar pliku wyjściowego nigdy nie będzie większy niż oryginał.";
            dict["StatusCompressPending"] = "Oczekuje";
            dict["StatusCompressing"] = "Kompresja";
            dict["StatusCompressSuccess"] = "Ukończono";
            dict["StatusCompressFailed"] = "Błąd";
            dict["StatusCompressSaved"] = "Zaoszczędzono: {0}";
            dict["StatusCompressAlreadyOpt"] = "Ominięto (już zoptymalizowany)";
        }
        else
        {
            // English translations (default)
            dict["SidebarTitle"] = "QUICKTOOLS";
            dict["SidebarSubtitle"] = "Desktop Utility Toolbox";
            dict["NavImages"] = "Image Converter";
            dict["NavPdf"] = "PDF Utilities";
            dict["NavSettings"] = "Settings";

            // Image Converter View
            dict["ImgTitle"] = "IMAGE CONVERTER";
            dict["ImgSubtitle"] = "High-Performance Parallel Bulk Processing Engine - .NET 10.0 WPF";
            dict["AddFiles"] = "Add Files...";
            dict["AddFolder"] = "Add Folder...";
            dict["ClearList"] = "Clear List";
            dict["SelectedCount"] = "Files selected: {0}";
            dict["FormatHeader"] = "TARGET FORMAT";
            dict["DestHeader"] = "DESTINATION DIRECTORY";
            dict["SaveSource"] = "Save in source directory";
            dict["SaveCustom"] = "Save in custom directory...";
            dict["BrowseFolder"] = "...";
            dict["ConvertBtn"] = "CONVERT IMAGES";
            dict["OpenLog"] = "Open Error Log";
            dict["ProgressIdle"] = "Overall Progress: Idle";
            dict["ProgressOverall"] = "Overall Progress: {0}% ({1}/{2})";
            dict["StatusPending"] = "Pending";
            dict["StatusProcessing"] = "Processing";
            dict["StatusCompleted"] = "Completed";
            dict["StatusFailed"] = "Failed";
            dict["MsgSuccess"] = "Conversion batch completed successfully!";
            dict["MsgFailed"] = "Conversion batch completed with errors.";
            dict["MsgWarning"] = "Warning";
            dict["MsgSelectDest"] = "Please select a custom destination directory.";
            dict["MsgReadFolderError"] = "Failed to read files from folder: {0}";
            dict["MsgWriteLogError"] = "Failed to write to converter_errors.log: {0}";
            dict["MsgOpenLogError"] = "Failed to open converter_errors.log: {0}";
            dict["MsgBatchComplete"] = "Conversion batch completed!\n\nSuccessful: {0}\nFailed: {1}\nTotal: {2}";

            // PDF Tools View
            dict["PdfTitle"] = "PDF UTILITIES";
            dict["PdfSubtitle"] = "Merge documents, extract specific page ranges, insert blank pages, or secure PDFs with password encryption.";
            dict["TabMerge"] = "Merge PDFs";
            dict["TabExtract"] = "Extract Pages";
            dict["TabInsert"] = "Insert Page";
            dict["TabEncrypt"] = "Encrypt PDF";
            dict["PdfMergeDest"] = "SAVE MERGED PDF TO";
            dict["PdfMergeBtn"] = "MERGE PDF DOCUMENTS";
            dict["PdfMergeAdd"] = "Add PDFs...";
            dict["PdfMergeRemove"] = "Remove";
            dict["PdfMergeUp"] = "Move Up";
            dict["PdfMergeDown"] = "Move Down";
            dict["PdfMergeClear"] = "Clear All";
            dict["PdfMergeSaveAs"] = "Save As...";
            dict["PdfExtractSource"] = "SOURCE PDF DOCUMENT";
            dict["PdfExtractRange"] = "PAGES TO KEEP (e.g., 1-4, 6, 8-10)";
            dict["PdfExtractDest"] = "SAVE EXTRACTED PDF TO";
            dict["PdfExtractBtn"] = "EXTRACT PAGES";
            dict["PdfInsertSource"] = "SOURCE PDF DOCUMENT";
            dict["PdfInsertAfter"] = "INSERT BLANK PAGE AFTER PAGE NUMBER (Enter 0 for very beginning)";
            dict["PdfInsertDest"] = "SAVE OUTPUT PDF TO";
            dict["PdfInsertBtn"] = "INSERT BLANK PAGE";
            dict["PdfEncryptSource"] = "SOURCE PDF DOCUMENT";
            dict["PdfEncryptUser"] = "SECURITY PASSWORD (required to open PDF)";
            dict["PdfEncryptDest"] = "SAVE ENCRYPTED PDF TO";
            dict["PdfEncryptBtn"] = "ENCRYPT PDF";

            dict["PdfMsgAddMerge"] = "Please add at least 2 PDF files to merge.";
            dict["PdfMsgSelectSave"] = "Please select where to save the merged PDF document.";
            dict["PdfMsgMergeSuccess"] = "PDF files merged successfully!";
            dict["PdfMsgMergeFailed"] = "Failed to merge PDF files: {0}";
            dict["PdfMsgSelectSource"] = "Please select a valid source PDF file.";
            dict["PdfMsgSelectRange"] = "Please specify the page range to extract (e.g. 1-3, 5).";
            dict["PdfMsgSelectDest"] = "Please select a destination path.";
            dict["PdfMsgExtractSuccess"] = "Pages extracted successfully!";
            dict["PdfMsgExtractFailed"] = "Failed to extract pages: {0}";
            dict["PdfMsgInsertSuccess"] = "Blank page inserted successfully!";
            dict["PdfMsgInsertFailed"] = "Failed to insert page: {0}";
            dict["PdfMsgSelectPassword"] = "Please enter a security password.";
            dict["PdfMsgEncryptSuccess"] = "PDF file encrypted successfully!";
            dict["PdfMsgEncryptFailed"] = "Failed to encrypt PDF file: {0}";
            dict["PdfMsgInvalidPageNum"] = "Please enter a valid page number (0 or greater).";

            // Images to PDF View
            dict["TabImagesToPdf"] = "Images to PDF";
            dict["PdfImagesToPdfDest"] = "SAVE PDF TO";
            dict["PdfImagesToPdfBtn"] = "CONVERT IMAGES TO PDF";
            dict["PdfImagesToAdd"] = "Add Images...";
            dict["PdfImagesToRemove"] = "Remove";
            dict["PdfImagesToUp"] = "Move Up";
            dict["PdfImagesToDown"] = "Move Down";
            dict["PdfImagesToClear"] = "Clear All";
            dict["PdfMsgAddImages"] = "Please add at least 1 image to convert.";
            dict["PdfMsgImagesSuccess"] = "Converted to PDF successfully!";
            dict["PdfMsgImagesFailed"] = "Failed to convert images to PDF: {0}";
            dict["DragDropPrompt"] = "Drag and drop your files here";

            // Rotate PDF View
            dict["TabRotatePdf"] = "Rotate PDF";
            dict["PdfRotateSource"] = "SOURCE PDF DOCUMENT";
            dict["PdfRotateAngle"] = "ROTATION ANGLE";
            dict["PdfRotateRange"] = "PAGES TO ROTATE (e.g. 1-4, 'all' for all)";
            dict["PdfRotateDest"] = "SAVE ROTATED PDF TO";
            dict["PdfRotateBtn"] = "ROTATE PDF PAGES";
            dict["PdfAngle90"] = "90° Clockwise";
            dict["PdfAngle180"] = "180°";
            dict["PdfAngle270"] = "270° Clockwise (90° Counter-Clockwise)";
            dict["PdfMsgRotateSuccess"] = "PDF pages rotated successfully!";
            dict["PdfMsgRotateFailed"] = "Failed to rotate PDF pages: {0}";

            // Password Generator & Multi-encrypt
            dict["PdfEncryptDestDir"] = "TARGET DESTINATION DIRECTORY";
            dict["PdfEncryptBtnMulti"] = "ENCRYPT PDF DOCUMENTS";
            dict["PdfGeneratorTitle"] = "SECURE PASSWORD GENERATOR";
            dict["PdfGenLength"] = "Password length: {0}";
            dict["PdfGenUpper"] = "Uppercase (A-Z)";
            dict["PdfGenLower"] = "Lowercase (a-z)";
            dict["PdfGenNumbers"] = "Numbers (0-9)";
            dict["PdfGenSymbols"] = "Special chars (!@#...)";
            dict["PdfGenBtn"] = "Generate";
            dict["PdfGenCopy"] = "Copy";
            dict["PdfGenApplyUser"] = "Use as Password";
            dict["PdfMsgEncryptSuccessMulti"] = "Successfully encrypted {0} PDF files!";
            dict["PdfMsgNoFilesEncrypt"] = "Please add PDF files to encrypt.";
            dict["PdfMsgCopied"] = "Password copied to clipboard!";

            // Settings View
            dict["SettingsTitle"] = "SETTINGS";
            dict["SettingsSubtitle"] = "Configure application theme color scheme and user interface language.";
            dict["SettingsThemeLabel"] = "COLOR SCHEME THEME";
            dict["SettingsLanguageLabel"] = "INTERFACE LANGUAGE";
            dict["SettingsSaveBtn"] = "SAVE SETTINGS";
            dict["SettingsSavedMsg"] = "Settings saved successfully!";
            dict["ThemeSystem"] = "System";
            dict["ThemeDark"] = "Dark";
            dict["ThemeLight"] = "Light";
            dict["LangSystem"] = "System";
            dict["LangPolish"] = "Polish";
            dict["LangEnglish"] = "English";
            dict["SettingsDefaultDirLabel"] = "DEFAULT OUTPUT DIRECTORY";

            // Compressor View
            dict["NavCompress"] = "Compressor";
            dict["CompTitle"] = "FILE COMPRESSOR";
            dict["CompSubtitle"] = "Lossless compression for images and PDF documents to reduce file size.";
            dict["TabCompImages"] = "Compress Images";
            dict["TabCompPdf"] = "Compress PDF";
            dict["CompBtnImages"] = "COMPRESS IMAGES";
            dict["CompBtnPdf"] = "COMPRESS PDF DOCUMENTS";
            dict["CompMsgAddImages"] = "Please add images to compress.";
            dict["CompMsgAddPdf"] = "Please add PDF files to compress.";
            dict["CompMsgSuccessImages"] = "Successfully compressed {0} images!";
            dict["CompMsgSuccessPdf"] = "Successfully compressed {0} PDF files!";
            dict["CompMsgFailed"] = "Compression failed: {0}";
            dict["CompHeaderOptions"] = "LOSSLESS COMPRESSION OPTIONS";
            dict["CompHeaderDest"] = "TARGET DESTINATION DIRECTORY";
            dict["CompLabelStrip"] = "Strip metadata (EXIF, IPTC, comments) - recommended";
            dict["CompInfoLossless"] = "All operations are lossless, preserving original quality. PDFs are optimized internally, and images are re-encoded (PNG lvl 9, JPEG Huffman + progressive, WebP lossless). The engine guarantees that the output size is never larger than the original.";
            dict["StatusCompressPending"] = "Pending";
            dict["StatusCompressing"] = "Compressing";
            dict["StatusCompressSuccess"] = "Completed";
            dict["StatusCompressFailed"] = "Failed";
            dict["StatusCompressSaved"] = "Saved: {0}";
            dict["StatusCompressAlreadyOpt"] = "Skipped (already optimized)";
        }
    }
}

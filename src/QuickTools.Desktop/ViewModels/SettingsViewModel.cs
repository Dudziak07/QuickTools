using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using QuickTools.Desktop.Common;

namespace QuickTools.Desktop.ViewModels;

/// <summary>
/// ViewModel managing application settings (theme, language, default output directory, and manual update check).
/// </summary>
public class SettingsViewModel : ObservableObject
{
    private const string ReleasesApiUrl = "https://api.github.com/repos/Dudziak07/QuickTools/releases/latest";
    private const string DefaultReleasePageUrl = "https://github.com/Dudziak07/QuickTools/releases/latest";

    private static readonly HttpClient SharedHttpClient = CreateHttpClient();

    private bool _isThemeSystem;
    private bool _isThemeDark;
    private bool _isThemeLight;

    private bool _isLangSystem;
    private bool _isLangPolish;
    private bool _isLangEnglish;

    private string _defaultOutputDir = string.Empty;
    private string _updateStatusText = string.Empty;
    private bool _isCheckingUpdates;
    private string? _updateDownloadUrl;

    public bool IsThemeSystem
    {
        get => _isThemeSystem;
        set => SetProperty(ref _isThemeSystem, value);
    }

    public bool IsThemeDark
    {
        get => _isThemeDark;
        set => SetProperty(ref _isThemeDark, value);
    }

    public bool IsThemeLight
    {
        get => _isThemeLight;
        set => SetProperty(ref _isThemeLight, value);
    }

    public bool IsLangSystem
    {
        get => _isLangSystem;
        set => SetProperty(ref _isLangSystem, value);
    }

    public bool IsLangPolish
    {
        get => _isLangPolish;
        set => SetProperty(ref _isLangPolish, value);
    }

    public bool IsLangEnglish
    {
        get => _isLangEnglish;
        set => SetProperty(ref _isLangEnglish, value);
    }

    public string DefaultOutputDir
    {
        get => _defaultOutputDir;
        set => SetProperty(ref _defaultOutputDir, value);
    }

    public string UpdateStatusText
    {
        get => _updateStatusText;
        set => SetProperty(ref _updateStatusText, value);
    }

    public bool IsCheckingUpdates
    {
        get => _isCheckingUpdates;
        set
        {
            if (SetProperty(ref _isCheckingUpdates, value))
            {
                CheckUpdatesCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public Visibility UpdateDownloadVisibility =>
        !string.IsNullOrEmpty(_updateDownloadUrl) ? Visibility.Visible : Visibility.Collapsed;

    public string CurrentVersionDisplay => $"v{GetCurrentVersion().ToString(3)}";

    public RelayCommand BrowseOutputDirCommand { get; }
    public RelayCommand SaveCommand { get; }
    public AsyncRelayCommand CheckUpdatesCommand { get; }
    public RelayCommand OpenUpdatePageCommand { get; }

    public SettingsViewModel()
    {
        BrowseOutputDirCommand = new RelayCommand(BrowseOutputDir);
        SaveCommand = new RelayCommand(SaveSettings);
        CheckUpdatesCommand = new AsyncRelayCommand(CheckForUpdatesAsync, () => !IsCheckingUpdates);
        OpenUpdatePageCommand = new RelayCommand(OpenUpdatePage, () => !string.IsNullOrEmpty(_updateDownloadUrl));

        LoadSettings();
    }

    public void LoadSettings()
    {
        string theme = ThemeAndLocaleManager.Theme;
        IsThemeSystem = theme.Equals("System", StringComparison.OrdinalIgnoreCase);
        IsThemeDark = theme.Equals("Dark", StringComparison.OrdinalIgnoreCase);
        IsThemeLight = theme.Equals("Light", StringComparison.OrdinalIgnoreCase);

        string lang = ThemeAndLocaleManager.Language;
        IsLangSystem = lang.Equals("System", StringComparison.OrdinalIgnoreCase);
        IsLangPolish = lang.Equals("pl", StringComparison.OrdinalIgnoreCase);
        IsLangEnglish = lang.Equals("en", StringComparison.OrdinalIgnoreCase);

        DefaultOutputDir = ThemeAndLocaleManager.DefaultOutputDir;
    }

    /// <summary>
    /// Compares a semantic tag string (e.g. "v1.3.0") against the currently running app version.
    /// </summary>
    public static bool IsNewerVersion(Version currentVersion, string? latestTag)
    {
        if (string.IsNullOrWhiteSpace(latestTag)) return false;
        string cleaned = latestTag.Trim().TrimStart('v', 'V');
        int dashIdx = cleaned.IndexOf('-');
        if (dashIdx > 0) cleaned = cleaned[..dashIdx];
        int plusIdx = cleaned.IndexOf('+');
        if (plusIdx > 0) cleaned = cleaned[..plusIdx];

        if (!Version.TryParse(cleaned, out var parsedLatest)) return false;

        var normCurrent = new Version(
            Math.Max(0, currentVersion.Major),
            Math.Max(0, currentVersion.Minor),
            Math.Max(0, currentVersion.Build));
        var normLatest = new Version(
            Math.Max(0, parsedLatest.Major),
            Math.Max(0, parsedLatest.Minor),
            Math.Max(0, parsedLatest.Build));

        return normLatest > normCurrent;
    }

    private async Task CheckForUpdatesAsync()
    {
        IsCheckingUpdates = true;
        _updateDownloadUrl = null;
        OnPropertyChanged(nameof(UpdateDownloadVisibility));
        OpenUpdatePageCommand.RaiseCanExecuteChanged();
        UpdateStatusText = ThemeAndLocaleManager.GetString("SettingsUpdateChecking", "Checking GitHub Releases...");

        try
        {
            using var response = await SharedHttpClient.GetAsync(ReleasesApiUrl);
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);

            string? tagName = doc.RootElement.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
            string? htmlUrl = doc.RootElement.TryGetProperty("html_url", out var urlProp) ? urlProp.GetString() : DefaultReleasePageUrl;

            Version current = GetCurrentVersion();
            if (IsNewerVersion(current, tagName))
            {
                _updateDownloadUrl = htmlUrl ?? DefaultReleasePageUrl;
                OnPropertyChanged(nameof(UpdateDownloadVisibility));
                OpenUpdatePageCommand.RaiseCanExecuteChanged();
                string fmt = ThemeAndLocaleManager.GetString("SettingsUpdateAvailable", "New version available: {0}");
                UpdateStatusText = string.Format(fmt, tagName);
            }
            else
            {
                string fmt = ThemeAndLocaleManager.GetString("SettingsUpdateUpToDate", "You are on the latest version ({0}).");
                UpdateStatusText = string.Format(fmt, $"v{current.ToString(3)}");
            }
        }
        catch
        {
            UpdateStatusText = ThemeAndLocaleManager.GetString("SettingsUpdateError", "Could not check for updates. Check your internet connection.");
        }
        finally
        {
            IsCheckingUpdates = false;
        }
    }

    private void OpenUpdatePage()
    {
        if (string.IsNullOrEmpty(_updateDownloadUrl)) return;
        try
        {
            Process.Start(new ProcessStartInfo(_updateDownloadUrl) { UseShellExecute = true });
        }
        catch { }
    }

    private static Version GetCurrentVersion()
        => typeof(SettingsViewModel).Assembly.GetName().Version ?? new Version(1, 2, 1);

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("QuickTools-Desktop/1.2.1");
        return client;
    }

    private void BrowseOutputDir()
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Select Default Output Folder",
            InitialDirectory = Directory.Exists(DefaultOutputDir) ? DefaultOutputDir : Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
        };

        if (dlg.ShowDialog() == true)
        {
            DefaultOutputDir = dlg.FolderName;
        }
    }

    private void SaveSettings()
    {
        if (IsThemeSystem) ThemeAndLocaleManager.Theme = "System";
        else if (IsThemeDark) ThemeAndLocaleManager.Theme = "Dark";
        else if (IsThemeLight) ThemeAndLocaleManager.Theme = "Light";

        if (IsLangSystem) ThemeAndLocaleManager.Language = "System";
        else if (IsLangPolish) ThemeAndLocaleManager.Language = "pl";
        else if (IsLangEnglish) ThemeAndLocaleManager.Language = "en";

        ThemeAndLocaleManager.DefaultOutputDir = DefaultOutputDir;

        ThemeAndLocaleManager.SaveSettings();
        ThemeAndLocaleManager.ApplyThemeAndLanguage();

        string savedMsg = Application.Current.TryFindResource("SettingsSavedMsg") as string ?? "Settings saved successfully!";
        string title = Application.Current.TryFindResource("SidebarTitle") as string ?? "Settings";
        MessageBox.Show(savedMsg, title, MessageBoxButton.OK, MessageBoxImage.Information);
    }
}

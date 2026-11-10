using System;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using QuickTools.Desktop.Common;

namespace QuickTools.Desktop.ViewModels;

/// <summary>
/// ViewModel managing application settings (theme, language, default output directory).
/// </summary>
public class SettingsViewModel : ObservableObject
{
    private bool _isThemeSystem;
    private bool _isThemeDark;
    private bool _isThemeLight;

    private bool _isLangSystem;
    private bool _isLangPolish;
    private bool _isLangEnglish;

    private string _defaultOutputDir = string.Empty;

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

    public RelayCommand BrowseOutputDirCommand { get; }
    public RelayCommand SaveCommand { get; }

    public SettingsViewModel()
    {
        BrowseOutputDirCommand = new RelayCommand(BrowseOutputDir);
        SaveCommand = new RelayCommand(SaveSettings);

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

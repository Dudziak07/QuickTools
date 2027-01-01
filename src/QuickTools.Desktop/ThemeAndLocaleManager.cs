using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;

namespace QuickTools.Desktop;

/// <summary>
/// Manages application-wide dynamic theme switching (Dark/Light) and localization (PL/EN)
/// using WPF XAML ResourceDictionaries and MergedDictionaries.
/// </summary>
public static class ThemeAndLocaleManager
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private static readonly string SettingsFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QuickTools"
    );
    private static readonly string SettingsFile = Path.Combine(SettingsFolder, "settings.json");

    private static ResourceDictionary? _activeThemeDictionary;
    private static ResourceDictionary? _activeLocaleDictionary;
    private static ResourceDictionary? _stylesDictionary;

    public static string Theme { get; set; } = "System"; // "System", "Dark", "Light"
    public static string Language { get; set; } = "System"; // "System", "pl", "en"
    public static string DefaultOutputDir { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
    public static bool IsLightTheme { get; private set; }

    public static string GetString(string key, string fallback = "")
    {
        try
        {
            if (Application.Current?.TryFindResource(key) is string s && !string.IsNullOrEmpty(s))
            {
                return s;
            }
        }
        catch { }
        return fallback;
    }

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
            if (File.Exists(SettingsFile))
            {
                string json = File.ReadAllText(SettingsFile);
                var model = JsonSerializer.Deserialize<AppSettingsModel>(json);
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
            if (!Directory.Exists(SettingsFolder))
            {
                Directory.CreateDirectory(SettingsFolder);
            }
            var model = new AppSettingsModel 
            { 
                Theme = Theme, 
                Language = Language, 
                DefaultOutputDir = DefaultOutputDir 
            };
            string json = JsonSerializer.Serialize(model, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsFile, json);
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
        IsLightTheme = isLight;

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

        var app = Application.Current;
        if (app != null)
        {
            var merged = app.Resources.MergedDictionaries;

            // Swap Theme Dictionary
            var themeUri = new Uri(isLight
                ? "pack://application:,,,/QuickTools;component/Themes/LightTheme.xaml"
                : "pack://application:,,,/QuickTools;component/Themes/DarkTheme.xaml", UriKind.Absolute);

            var newThemeDict = new ResourceDictionary { Source = themeUri };
            if (_activeThemeDictionary != null)
            {
                merged.Remove(_activeThemeDictionary);
            }
            merged.Add(newThemeDict);
            _activeThemeDictionary = newThemeDict;

            // Swap Localization Dictionary
            var localeUri = new Uri(activeLang == "pl"
                ? "pack://application:,,,/QuickTools;component/Localization/Strings.pl.xaml"
                : "pack://application:,,,/QuickTools;component/Localization/Strings.en.xaml", UriKind.Absolute);

            var newLocaleDict = new ResourceDictionary { Source = localeUri };
            if (_activeLocaleDictionary != null)
            {
                merged.Remove(_activeLocaleDictionary);
            }
            merged.Add(newLocaleDict);
            _activeLocaleDictionary = newLocaleDict;

            // Ensure Control Styles dictionary is loaded
            if (_stylesDictionary == null)
            {
                foreach (var dict in merged)
                {
                    if (dict.Source != null && dict.Source.ToString().EndsWith("Themes/Styles.xaml", StringComparison.OrdinalIgnoreCase))
                    {
                        _stylesDictionary = dict;
                        break;
                    }
                }

                if (_stylesDictionary == null)
                {
                    var stylesUri = new Uri("pack://application:,,,/QuickTools;component/Themes/Styles.xaml", UriKind.Absolute);
                    _stylesDictionary = new ResourceDictionary { Source = stylesUri };
                    merged.Add(_stylesDictionary);
                }
            }
        }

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
}

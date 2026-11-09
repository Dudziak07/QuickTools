using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace QuickTools.Desktop.Views;

/// <summary>
/// Code-behind for the declarative XAML settings interface.
/// </summary>
public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        LoadCurrentSelections();
    }

    private void LoadCurrentSelections()
    {
        // Theme Selection
        if (ThemeAndLocaleManager.Theme.Equals("System", StringComparison.OrdinalIgnoreCase))
            ThemeSystemRadio.IsChecked = true;
        else if (ThemeAndLocaleManager.Theme.Equals("Dark", StringComparison.OrdinalIgnoreCase))
            ThemeDarkRadio.IsChecked = true;
        else if (ThemeAndLocaleManager.Theme.Equals("Light", StringComparison.OrdinalIgnoreCase))
            ThemeLightRadio.IsChecked = true;

        // Language Selection
        if (ThemeAndLocaleManager.Language.Equals("System", StringComparison.OrdinalIgnoreCase))
            LangSystemRadio.IsChecked = true;
        else if (ThemeAndLocaleManager.Language.Equals("pl", StringComparison.OrdinalIgnoreCase))
            LangPolishRadio.IsChecked = true;
        else if (ThemeAndLocaleManager.Language.Equals("en", StringComparison.OrdinalIgnoreCase))
            LangEnglishRadio.IsChecked = true;

        // Default Output Directory
        DirTextBox.Text = ThemeAndLocaleManager.DefaultOutputDir;
    }

    private void OnBrowseDirClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Select Default Output Folder",
            InitialDirectory = Directory.Exists(DirTextBox.Text) ? DirTextBox.Text : Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
        };
        if (dlg.ShowDialog() == true)
        {
            DirTextBox.Text = dlg.FolderName;
        }
    }

    private void OnSaveClicked(object sender, RoutedEventArgs e)
    {
        // Apply theme choice
        if (ThemeSystemRadio.IsChecked == true)
            ThemeAndLocaleManager.Theme = "System";
        else if (ThemeDarkRadio.IsChecked == true)
            ThemeAndLocaleManager.Theme = "Dark";
        else if (ThemeLightRadio.IsChecked == true)
            ThemeAndLocaleManager.Theme = "Light";

        // Apply language choice
        if (LangSystemRadio.IsChecked == true)
            ThemeAndLocaleManager.Language = "System";
        else if (LangPolishRadio.IsChecked == true)
            ThemeAndLocaleManager.Language = "pl";
        else if (LangEnglishRadio.IsChecked == true)
            ThemeAndLocaleManager.Language = "en";

        // Apply default folder path
        ThemeAndLocaleManager.DefaultOutputDir = DirTextBox.Text;

        ThemeAndLocaleManager.SaveSettings();
        ThemeAndLocaleManager.ApplyThemeAndLanguage();

        string savedMsg = TryFindResource("SettingsSavedMsg") as string ?? "Settings saved successfully!";
        MessageBox.Show(savedMsg, TryFindResource("SidebarTitle") as string ?? "Settings", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}

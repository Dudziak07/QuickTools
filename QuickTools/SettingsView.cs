using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ImageConverter;

/// <summary>
/// A graphical WPF user control providing the settings interface to change theme and language.
/// </summary>
public class SettingsView : UserControl
{
    private RadioButton _themeSystem = null!;
    private RadioButton _themeDark = null!;
    private RadioButton _themeLight = null!;

    private RadioButton _langSystem = null!;
    private RadioButton _langPolish = null!;
    private RadioButton _langEnglish = null!;

    private Button _saveBtn = null!;

    public SettingsView()
    {
        SetResourceReference(BackgroundProperty, "WindowBgBrush");
        SetResourceReference(ForegroundProperty, "TextWhiteBrush");

        CreateLayout();

        ThemeAndLocaleManager.ResourceChanged += RefreshLocalizedTexts;
        RefreshLocalizedTexts();
        LoadCurrentSelections();
    }

    private void CreateLayout()
    {
        var rootGrid = new Grid { Margin = new Thickness(10) };
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Content
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Save Button

        // --- HEADER ---
        var headerPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 15) };
        var titleText = new TextBlock
        {
            FontSize = 24,
            FontWeight = FontWeights.Bold
        };
        titleText.SetResourceReference(TextBlock.TextProperty, "SettingsTitle");
        titleText.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");

        var subtitleText = new TextBlock
        {
            FontSize = 11,
            Margin = new Thickness(2, 2, 0, 0)
        };
        subtitleText.SetResourceReference(TextBlock.TextProperty, "SettingsSubtitle");
        subtitleText.SetResourceReference(TextBlock.ForegroundProperty, "TextGreyBrush");

        headerPanel.Children.Add(titleText);
        headerPanel.Children.Add(subtitleText);
        Grid.SetRow(headerPanel, 0);
        rootGrid.Children.Add(headerPanel);

        // --- CONTENT ---
        var contentPanel = new StackPanel();
        Grid.SetRow(contentPanel, 1);
        rootGrid.Children.Add(contentPanel);

        // Theme Selection Card
        var themeCard = CreateSettingsCard("SettingsThemeLabel");
        
        _themeSystem = new RadioButton { GroupName = "ThemeGroup", Margin = new Thickness(0, 5, 0, 5) };
        _themeSystem.SetResourceReference(RadioButton.ContentProperty, "ThemeSystem");
        _themeSystem.SetResourceReference(RadioButton.ForegroundProperty, "TextWhiteBrush");

        _themeDark = new RadioButton { GroupName = "ThemeGroup", Margin = new Thickness(0, 5, 0, 5) };
        _themeDark.SetResourceReference(RadioButton.ContentProperty, "ThemeDark");
        _themeDark.SetResourceReference(RadioButton.ForegroundProperty, "TextWhiteBrush");

        _themeLight = new RadioButton { GroupName = "ThemeGroup", Margin = new Thickness(0, 5, 0, 5) };
        _themeLight.SetResourceReference(RadioButton.ContentProperty, "ThemeLight");
        _themeLight.SetResourceReference(RadioButton.ForegroundProperty, "TextWhiteBrush");

        themeCard.Children.Add(_themeSystem);
        themeCard.Children.Add(_themeDark);
        themeCard.Children.Add(_themeLight);
        contentPanel.Children.Add(CreateBorderContainer(themeCard));

        // Language Selection Card
        var langCard = CreateSettingsCard("SettingsLanguageLabel");
        
        _langSystem = new RadioButton { GroupName = "LangGroup", Margin = new Thickness(0, 5, 0, 5) };
        _langSystem.SetResourceReference(RadioButton.ContentProperty, "LangSystem");
        _langSystem.SetResourceReference(RadioButton.ForegroundProperty, "TextWhiteBrush");

        _langPolish = new RadioButton { GroupName = "LangGroup", Margin = new Thickness(0, 5, 0, 5) };
        _langPolish.SetResourceReference(RadioButton.ContentProperty, "LangPolish");
        _langPolish.SetResourceReference(RadioButton.ForegroundProperty, "TextWhiteBrush");

        _langEnglish = new RadioButton { GroupName = "LangGroup", Margin = new Thickness(0, 5, 0, 5) };
        _langEnglish.SetResourceReference(RadioButton.ContentProperty, "LangEnglish");
        _langEnglish.SetResourceReference(RadioButton.ForegroundProperty, "TextWhiteBrush");

        langCard.Children.Add(_langSystem);
        langCard.Children.Add(_langPolish);
        langCard.Children.Add(_langEnglish);
        contentPanel.Children.Add(CreateBorderContainer(langCard));

        // --- SAVE BUTTON ---
        _saveBtn = new Button { Height = 40, Margin = new Thickness(0, 10, 0, 0) };
        StyleButton(_saveBtn, "AccentBrush", "TextWhiteBrush", "AccentHoverBrush");
        _saveBtn.Click += OnSaveClicked;
        Grid.SetRow(_saveBtn, 2);
        rootGrid.Children.Add(_saveBtn);

        Content = rootGrid;
    }

    private void LoadCurrentSelections()
    {
        // Theme Selection
        if (ThemeAndLocaleManager.Theme.Equals("System", StringComparison.OrdinalIgnoreCase))
            _themeSystem.IsChecked = true;
        else if (ThemeAndLocaleManager.Theme.Equals("Dark", StringComparison.OrdinalIgnoreCase))
            _themeDark.IsChecked = true;
        else if (ThemeAndLocaleManager.Theme.Equals("Light", StringComparison.OrdinalIgnoreCase))
            _themeLight.IsChecked = true;

        // Language Selection
        if (ThemeAndLocaleManager.Language.Equals("System", StringComparison.OrdinalIgnoreCase))
            _langSystem.IsChecked = true;
        else if (ThemeAndLocaleManager.Language.Equals("pl", StringComparison.OrdinalIgnoreCase))
            _langPolish.IsChecked = true;
        else if (ThemeAndLocaleManager.Language.Equals("en", StringComparison.OrdinalIgnoreCase))
            _langEnglish.IsChecked = true;
    }

    private void OnSaveClicked(object sender, RoutedEventArgs e)
    {
        // Apply theme choice
        if (_themeSystem.IsChecked == true)
            ThemeAndLocaleManager.Theme = "System";
        else if (_themeDark.IsChecked == true)
            ThemeAndLocaleManager.Theme = "Dark";
        else if (_themeLight.IsChecked == true)
            ThemeAndLocaleManager.Theme = "Light";

        // Apply language choice
        if (_langSystem.IsChecked == true)
            ThemeAndLocaleManager.Language = "System";
        else if (_langPolish.IsChecked == true)
            ThemeAndLocaleManager.Language = "pl";
        else if (_langEnglish.IsChecked == true)
            ThemeAndLocaleManager.Language = "en";

        ThemeAndLocaleManager.SaveSettings();
        ThemeAndLocaleManager.ApplyThemeAndLanguage();

        string savedMsg = TryFindResource("SettingsSavedMsg") as string ?? "Settings saved successfully!";
        MessageBox.Show(savedMsg, TryFindResource("SidebarTitle") as string ?? "Settings", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void RefreshLocalizedTexts()
    {
        if (_saveBtn != null)
        {
            _saveBtn.Content = TryFindResource("SettingsSaveBtn") as string ?? "SAVE SETTINGS";
        }
    }

    private static StackPanel CreateSettingsCard(string headerKey)
    {
        var panel = new StackPanel();
        var headerLabel = new TextBlock
        {
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 8)
        };
        headerLabel.SetResourceReference(TextBlock.TextProperty, headerKey);
        headerLabel.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        panel.Children.Add(headerLabel);
        return panel;
    }

    private static Border CreateBorderContainer(UIElement content)
    {
        var border = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 0, 10),
            Child = content
        };
        border.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        border.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        return border;
    }

    private static void StyleButton(Button btn, string bgKey, string fgKey, string hoverBgKey)
    {
        btn.SetResourceReference(Button.BackgroundProperty, bgKey);
        btn.SetResourceReference(Button.ForegroundProperty, fgKey);
        btn.BorderThickness = new Thickness(0);
        btn.Padding = new Thickness(15, 6, 15, 6);
        btn.FontWeight = FontWeights.Bold;
        btn.Cursor = Cursors.Hand;

        var template = new ControlTemplate(typeof(Button));
        var borderFactory = new FrameworkElementFactory(typeof(Border)) { Name = "ButtonBorder" };
        borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
        borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));

        var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        presenterFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenterFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        presenterFactory.SetValue(ContentPresenter.MarginProperty, new TemplateBindingExtension(Button.PaddingProperty));

        borderFactory.AppendChild(presenterFactory);
        template.VisualTree = borderFactory;

        var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension(hoverBgKey), "ButtonBorder"));
        template.Triggers.Add(hoverTrigger);

        btn.Template = template;
    }
}

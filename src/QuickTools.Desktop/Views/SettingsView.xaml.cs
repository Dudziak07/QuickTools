using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using QuickTools.Desktop.ViewModels;

namespace QuickTools.Desktop.Views;

/// <summary>
/// Code-behind for the declarative XAML settings interface, bound to <see cref="SettingsViewModel"/>.
/// </summary>
public partial class SettingsView : UserControl
{
    public SettingsViewModel ViewModel { get; }

    public SettingsView()
    {
        InitializeComponent();
        ViewModel = App.Services.GetRequiredService<SettingsViewModel>();
        DataContext = ViewModel;
    }
}

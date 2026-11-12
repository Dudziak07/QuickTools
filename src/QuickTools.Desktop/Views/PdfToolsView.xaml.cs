using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using QuickTools.Desktop.ViewModels;

namespace QuickTools.Desktop.Views;

/// <summary>
/// A graphical WPF user control providing an interface for all PDF-related operations.
/// </summary>
public partial class PdfToolsView : UserControl
{
    public PdfToolsViewModel ViewModel { get; }

    private bool _syncingPassword;

    public PdfToolsView()
    {
        InitializeComponent();

        ViewModel = App.Services.GetRequiredService<PdfToolsViewModel>();
        DataContext = ViewModel;

        UserPasswordBox.PasswordChanged += OnUserPasswordChanged;
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        ThemeAndLocaleManager.ResourceChanged += OnLocaleOrThemeChanged;
        Unloaded += OnViewUnloaded;
    }

    private void OnViewUnloaded(object sender, RoutedEventArgs e)
    {
        ThemeAndLocaleManager.ResourceChanged -= OnLocaleOrThemeChanged;
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }

    private void OnLocaleOrThemeChanged() => ViewModel.RefreshLocalization();

    private void OnUserPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (_syncingPassword) return;
        _syncingPassword = true;
        try
        {
            ViewModel.EncryptPassword = UserPasswordBox.Password;
        }
        finally
        {
            _syncingPassword = false;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PdfToolsViewModel.EncryptPassword) && !_syncingPassword)
        {
            if (UserPasswordBox.Password != ViewModel.EncryptPassword)
            {
                _syncingPassword = true;
                try
                {
                    UserPasswordBox.Password = ViewModel.EncryptPassword ?? string.Empty;
                }
                finally
                {
                    _syncingPassword = false;
                }
            }
        }
    }

    private void OnPdfDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnImagesDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnMergeListDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            ViewModel.AddMergePaths(paths);
    }

    private void OnEncryptContainerDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            ViewModel.AddEncryptPaths(paths);
    }

    private void OnImagesDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            ViewModel.AddImagePaths(paths);
    }

    private static string? GetSinglePdfDrop(DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0)
        {
            string file = paths[0];
            if (File.Exists(file) && file.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                return file;
        }
        return null;
    }

    private void OnExtractDrop(object sender, DragEventArgs e)
    {
        if (GetSinglePdfDrop(e) is string file) ViewModel.SetExtractSource(file);
    }

    private void OnSplitDrop(object sender, DragEventArgs e)
    {
        if (GetSinglePdfDrop(e) is string file) ViewModel.SetSplitSource(file);
    }

    private void OnInsertDrop(object sender, DragEventArgs e)
    {
        if (GetSinglePdfDrop(e) is string file) ViewModel.SetInsertSource(file);
    }

    private void OnDecryptDrop(object sender, DragEventArgs e)
    {
        if (GetSinglePdfDrop(e) is string file) ViewModel.SetDecryptSource(file);
    }

    private void OnPdfToImagesDrop(object sender, DragEventArgs e)
    {
        if (GetSinglePdfDrop(e) is string file) ViewModel.SetPdfToImagesSource(file);
    }

    private void OnRotateDrop(object sender, DragEventArgs e)
    {
        if (GetSinglePdfDrop(e) is string file) ViewModel.SetRotateSource(file);
    }
}

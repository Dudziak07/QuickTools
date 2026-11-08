using System;
using System.Windows;

namespace QuickTools.Desktop.Resources;

/// <summary>
/// Provides strongly-typed and dynamic access to localized application resources.
/// </summary>
public static class AppResources
{
    public static string GetString(string key, string fallback = "")
    {
        return Application.Current?.TryFindResource(key) as string ?? fallback;
    }

    public static string Format(string key, params object[] args)
    {
        var template = GetString(key);
        return string.IsNullOrEmpty(template) ? string.Empty : string.Format(template, args);
    }
}


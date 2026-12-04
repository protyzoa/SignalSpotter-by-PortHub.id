using System.Windows;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace SignalSpotter.App.Services;

/// <summary>Applies the chosen color scheme through WPF-UI.</summary>
public static class ThemeService
{
    public static void Apply(AppTheme theme)
    {
        // The watcher only accepts windows that have finished loading.
        var window = Application.Current?.MainWindow is { IsLoaded: true } w ? w : null;
        if (window is not null)
        {
            try { SystemThemeWatcher.UnWatch(window); }
            catch (InvalidOperationException) { /* was not being watched */ }
        }

        switch (theme)
        {
            case AppTheme.Light:
                ApplicationThemeManager.Apply(ApplicationTheme.Light, WindowBackdropType.Mica);
                break;
            case AppTheme.Dark:
                ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.Mica);
                break;
            default:
                ApplicationThemeManager.ApplySystemTheme();
                if (window is not null) SystemThemeWatcher.Watch(window, WindowBackdropType.Mica);
                break;
        }
    }
}

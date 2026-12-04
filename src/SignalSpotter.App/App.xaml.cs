using System.Windows;
using System.Windows.Threading;
using SignalSpotter.App.Localization;
using SignalSpotter.App.Services;
using SignalSpotter.App.ViewModels;
using SignalSpotter.Core.Signals;

namespace SignalSpotter.App;

public partial class App : Application
{
    private ScannerService? _scanner;

    public static new App? Current => Application.Current as App;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        var store = new SettingsStore();
        var settings = store.Load();
        Loc.Instance.Language = settings.Language ?? Loc.SystemDefault();

        _scanner = new ScannerService(new TrackerOptions { SmoothingAlpha = settings.SmoothingAlpha });
        var vm = new MainViewModel(_scanner, store, settings with { Language = Loc.Instance.Language });
        var window = new MainWindow { DataContext = vm };
        MainWindow = window;
        window.Loaded += (_, _) => ThemeService.Apply(settings.Theme);
        window.Show();

        await _scanner.StartAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        (MainWindow?.DataContext as IDisposable)?.Dispose();
        // Stop radios quickly; don't block shutdown for long.
        _scanner?.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(2));
        base.OnExit(e);
    }

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(e.Exception.Message, "SignalSpotter", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}

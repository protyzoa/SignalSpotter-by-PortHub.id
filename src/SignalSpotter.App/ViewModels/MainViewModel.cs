using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Data;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SignalSpotter.App.Localization;
using SignalSpotter.App.Services;
using SignalSpotter.Core.Radar;
using SignalSpotter.Core.Signals;
using SignalSpotter.Scanning;

namespace SignalSpotter.App.ViewModels;

public enum AppPage
{
    Radar,
    Hunt,
    Signals,
    Settings,
}

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    public void Dispose()
    {
        _timer.Stop();
        _beeper.Dispose();
    }

    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(500);

    private readonly ScannerService _scanner;
    private readonly SettingsStore _store;
    private readonly Dictionary<string, SignalItemViewModel> _byId = new();
    private readonly DispatcherTimer _timer;
    private AppSettings _settings;
    private bool _loading;

    public MainViewModel(ScannerService scanner, SettingsStore store, AppSettings settings)
    {
        _scanner = scanner;
        _store = store;
        _settings = settings;

        SignalsView = CollectionViewSource.GetDefaultView(Signals);
        SignalsView.Filter = o => o is SignalItemViewModel s && IsVisible(s);
        SignalsView.SortDescriptions.Add(new SortDescription(nameof(SignalItemViewModel.SmoothedRssi), ListSortDirection.Descending));
        if (SignalsView is ICollectionViewLiveShaping live)
        {
            live.IsLiveSorting = true;
            live.LiveSortingProperties.Add(nameof(SignalItemViewModel.SmoothedRssi));
        }

        _loading = true;
        SelectedLanguage = Loc.Languages.First(l => l.Code == Loc.Instance.Language);
        SelectedTheme = Themes.First(t => t.Value == settings.Theme);
        ShowWifi = settings.ShowWifi;
        ShowBle = settings.ShowBle;
        RadarRange = RadarMath.Zoom(settings.RadarRange, 0);
        LoadDistance(settings.Distance, settings.SmoothingAlpha);
        _loading = false;

        _scanner.StatusChanged += (_, _) => App.Current?.Dispatcher.BeginInvoke(UpdateStatus);
        Loc.Instance.LanguageChanged += (_, _) =>
        {
            RebuildThemeNames();
            Refresh();
            UpdateStatus();
            OnPropertyChanged(nameof(PauseLabel));
            OnPropertyChanged(nameof(AboutText));
            OnPropertyChanged(nameof(SoundLabel));
            OnPropertyChanged(nameof(BeepSoundName));
            OnPropertyChanged(nameof(BeepError));
        };

        _beeper = new DetectorBeeper();
        InitBeepSound();
        _loading = true;
        IsSoundOn = settings.HuntSound;
        _loading = false;

        _timer = new DispatcherTimer(RefreshInterval, DispatcherPriority.Background, (_, _) => Refresh(), App.Current!.Dispatcher);
        _timer.Start();
        UpdateStatus();
    }

    // ------------------------------------------------------------------ signals

    public ObservableCollection<SignalItemViewModel> Signals { get; } = [];

    /// <summary>Filtered + sorted view shared by the radar, the side list and the table.</summary>
    public ICollectionView SignalsView { get; }

    [ObservableProperty] private SignalItemViewModel? _selectedSignal;
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private bool _showWifi = true;
    [ObservableProperty] private bool _showBle = true;
    [ObservableProperty] private string _countsText = "";

    partial void OnSearchTextChanged(string value) => SignalsView.Refresh();
    partial void OnShowWifiChanged(bool value) { SignalsView.Refresh(); SaveSettings(); }
    partial void OnShowBleChanged(bool value) { SignalsView.Refresh(); SaveSettings(); }

    // ------------------------------------------------------------------ radar zoom

    /// <summary>Distance of the radar's outer ring (m). The radar's wheel/keys change it too.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRadarZoomed))]
    [NotifyCanExecuteChangedFor(nameof(ZoomInCommand), nameof(ZoomOutCommand))]
    private double _radarRange = RadarMath.DefaultMaxMeters;

    public bool IsRadarZoomed => RadarRange != RadarMath.DefaultMaxMeters;

    partial void OnRadarRangeChanged(double value) => SaveSettings();

    private bool CanZoomIn() => RadarRange > RadarMath.ZoomLevels[0];
    private bool CanZoomOut() => RadarRange < RadarMath.ZoomLevels[^1];

    [RelayCommand(CanExecute = nameof(CanZoomIn))]
    private void ZoomIn() => RadarRange = RadarMath.Zoom(RadarRange, -1);

    [RelayCommand(CanExecute = nameof(CanZoomOut))]
    private void ZoomOut() => RadarRange = RadarMath.Zoom(RadarRange, 1);

    [RelayCommand]
    private void ResetZoom() => RadarRange = RadarMath.DefaultMaxMeters;

    private bool IsVisible(SignalItemViewModel s) =>
        (s.IsWifi ? ShowWifi : ShowBle)
        && (string.IsNullOrWhiteSpace(SearchText) || s.Matches(SearchText.Trim()));

    private void Refresh()
    {
        if (IsPaused) return;
        var now = DateTimeOffset.Now;
        var snapshot = _scanner.Tracker.Snapshot(now);
        var distance = _settings.Distance;

        var seen = new HashSet<string>();
        var added = false;
        foreach (var s in snapshot)
        {
            seen.Add(s.Id);
            double? calibrated = _settings.Calibrations.TryGetValue(s.Id, out var c) ? c : null;
            if (!_byId.TryGetValue(s.Id, out var item))
            {
                item = new SignalItemViewModel(s.Id, s.Kind);
                _byId.Add(s.Id, item);
                item.Update(s, distance, calibrated, now);
                Signals.Add(item);
                added = true;
                // The hunted signal came back after expiring: pick it up again.
                if (s.Id == _lostTargetId && SelectedSignal is null) SelectedSignal = item;
            }
            else
            {
                item.Update(s, distance, calibrated, now);
            }
        }
        foreach (var gone in _byId.Keys.Where(id => !seen.Contains(id)).ToList())
        {
            if (SelectedSignal?.Id == gone) _lostTargetId = gone;
            Signals.Remove(_byId[gone]);
            _byId.Remove(gone);
        }
        if (added && !string.IsNullOrWhiteSpace(SearchText)) SignalsView.Refresh();

        CountsText = Loc.Instance.Format("Status_Counts",
            Signals.Count(s => s.IsWifi), Signals.Count(s => s.IsBle));
        UpdateHunt(now);
        RefreshTick++;
    }

    /// <summary>Incremented on every refresh so the radar knows to repaint blips.</summary>
    [ObservableProperty] private long _refreshTick;

    // ------------------------------------------------------------------ toolbar

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PauseLabel))]
    private bool _isPaused;

    public string PauseLabel => Loc.Instance[IsPaused ? "Action_Resume" : "Action_Pause"];

    [RelayCommand]
    private async Task TogglePauseAsync()
    {
        IsPaused = !IsPaused;
        if (IsPaused) await _scanner.StopAsync();
        else await _scanner.StartAsync();
        UpdateStatus();
    }

    [RelayCommand]
    private void Clear()
    {
        _scanner.Tracker.Clear();
        Signals.Clear();
        _byId.Clear();
        SelectedSignal = null;
        _lostTargetId = null;
        CountsText = Loc.Instance.Format("Status_Counts", 0, 0);
    }

    // ------------------------------------------------------------------ navigation

    [ObservableProperty] private int _selectedPageIndex;

    public AppPage CurrentPage => (AppPage)SelectedPageIndex;

    partial void OnSelectedPageIndexChanged(int value)
    {
        OnPropertyChanged(nameof(CurrentPage));
        UpdateHunt(DateTimeOffset.Now);
    }

    // ------------------------------------------------------------------ status bar & banners

    [ObservableProperty] private string _wifiStatusText = "";
    [ObservableProperty] private string _bleStatusText = "";
    [ObservableProperty] private bool _wifiOk;
    [ObservableProperty] private bool _bleOk;
    [ObservableProperty] private bool _showLocationBanner;
    [ObservableProperty] private bool _showBluetoothBanner;

    private void UpdateStatus()
    {
        (WifiStatusText, WifiOk) = Describe(_scanner.Wifi.Status);
        (BleStatusText, BleOk) = Describe(_scanner.Ble.Status);
        ShowLocationBanner = _scanner.Wifi.Status.State == SourceState.AccessDenied;
        ShowBluetoothBanner = _scanner.Ble.Status.State == SourceState.RadioOff;
    }

    private (string, bool) Describe(SourceStatus s)
    {
        var loc = Loc.Instance;
        return s.State switch
        {
            SourceState.Running => (s.AdapterName ?? "", true),
            SourceState.Starting => (loc["Status_Starting"], false),
            SourceState.Stopped => (loc["Status_Paused"], false),
            SourceState.Unavailable => (loc["Status_Unavailable"], false),
            SourceState.RadioOff => (loc["Status_RadioOff"], false),
            SourceState.AccessDenied => (loc["Status_AccessDenied"], false),
            _ => (loc.Format("Status_Error", s.Detail ?? s.ErrorCode?.ToString() ?? "?"), false),
        };
    }

    [RelayCommand]
    private static void OpenLocationSettings() => OpenUri("ms-settings:privacy-location");

    [RelayCommand]
    private static void OpenBluetoothSettings() => OpenUri("ms-settings:bluetooth");

    private static void OpenUri(string uri)
    {
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
        catch { /* settings app unavailable */ }
    }

    // ------------------------------------------------------------------ settings

    public IReadOnlyList<LanguageOption> Languages => Loc.Languages;

    [ObservableProperty] private LanguageOption? _selectedLanguage;

    partial void OnSelectedLanguageChanged(LanguageOption? value)
    {
        if (value is null) return;
        Loc.Instance.Language = value.Code;
        SaveSettings();
    }

    public ObservableCollection<ThemeOption> Themes { get; } =
    [
        new(AppTheme.System, ""), new(AppTheme.Dark, ""), new(AppTheme.Light, ""),
    ];

    [ObservableProperty] private ThemeOption? _selectedTheme;

    partial void OnSelectedThemeChanged(ThemeOption? value)
    {
        if (value is null) return;
        ThemeService.Apply(value.Value);
        SaveSettings();
    }

    private void RebuildThemeNames()
    {
        foreach (var t in Themes) t.Name = Loc.Instance[$"Theme_{t.Value}"];
    }

    [ObservableProperty] private double _pathLossExponent;
    [ObservableProperty] private double _wifiP1m24;
    [ObservableProperty] private double _wifiP1m5;
    [ObservableProperty] private double _wifiP1m6;
    [ObservableProperty] private double _bleP1m;
    [ObservableProperty] private double _smoothingAlpha;

    partial void OnPathLossExponentChanged(double value) => ApplyDistance();
    partial void OnWifiP1m24Changed(double value) => ApplyDistance();
    partial void OnWifiP1m5Changed(double value) => ApplyDistance();
    partial void OnWifiP1m6Changed(double value) => ApplyDistance();
    partial void OnBleP1mChanged(double value) => ApplyDistance();
    partial void OnSmoothingAlphaChanged(double value) => ApplyDistance();

    private void LoadDistance(DistanceSettings d, double alpha)
    {
        PathLossExponent = d.PathLossExponent;
        WifiP1m24 = d.WifiP1m24;
        WifiP1m5 = d.WifiP1m5;
        WifiP1m6 = d.WifiP1m6;
        BleP1m = d.BleP1m;
        SmoothingAlpha = alpha;
        RebuildThemeNames();
    }

    private void ApplyDistance()
    {
        if (_loading) return;
        _scanner.Tracker.Options = _scanner.Tracker.Options with { SmoothingAlpha = Math.Clamp(SmoothingAlpha, 0.05, 1) };
        SaveSettings();
        Refresh();
    }

    [RelayCommand]
    private void ResetDistance()
    {
        _loading = true;
        LoadDistance(new DistanceSettings(), new AppSettings().SmoothingAlpha);
        _loading = false;
        ApplyDistance();
    }

    public string AboutText => Loc.Instance.Format("About_Text",
        typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "");

    private void SaveSettings()
    {
        if (_loading) return;
        _settings = _settings with
        {
            Language = Loc.Instance.Language,
            Theme = SelectedTheme?.Value ?? AppTheme.Dark,
            ShowWifi = ShowWifi,
            ShowBle = ShowBle,
            RadarRange = RadarRange,
            HuntSound = IsSoundOn,
            SmoothingAlpha = SmoothingAlpha,
            Distance = new DistanceSettings
            {
                PathLossExponent = PathLossExponent,
                WifiP1m24 = WifiP1m24,
                WifiP1m5 = WifiP1m5,
                WifiP1m6 = WifiP1m6,
                BleP1m = BleP1m,
            },
        };
        _store.Save(_settings);
        OnPropertyChanged(nameof(AboutText));
    }
}

public sealed partial class ThemeOption(AppTheme value, string name) : ObservableObject
{
    public AppTheme Value { get; } = value;

    [ObservableProperty] private string _name = name;
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SignalSpotter.App.Localization;
using SignalSpotter.App.Services;
using SignalSpotter.Core.Hunt;
using SignalSpotter.Core.Signals;
using Wpf.Ui.Controls;

namespace SignalSpotter.App.ViewModels;

/// <summary>Hunt mode: follow one signal and tell whether you are getting closer (ported from Wi-Rad).</summary>
public sealed partial class MainViewModel
{
    private readonly DetectorBeeper _beeper;
    private readonly PeakTracker _peak = new();

    /// <summary>Id of the hunted signal while it is temporarily gone (expired), so it can be picked up again.</summary>
    private string? _lostTargetId;

    public bool HasHuntTarget => SelectedSignal is not null;

    [ObservableProperty] private bool _huntLost;
    [ObservableProperty] private double _proximity;
    [ObservableProperty] private HeatLevel _heat;
    [ObservableProperty] private string _heatText = "";
    [ObservableProperty] private string _huntSubText = "";
    [ObservableProperty] private string _huntTrendArrow = "•";
    [ObservableProperty] private string _huntTrendText = "";
    [ObservableProperty] private string _huntSlopeText = "";
    [ObservableProperty] private int _huntTrendDirection;
    [ObservableProperty] private string _huntPeakText = "–";
    [ObservableProperty] private string _huntModelText = "";
    [ObservableProperty] private string _huntRateText = "";
    [ObservableProperty] private bool _huntFastRate;
    [ObservableProperty] private bool _showConnectTip;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SoundLabel))]
    private bool _isSoundOn;

    public string SoundLabel => Loc.Instance[IsSoundOn ? "Hunt_SoundOn" : "Hunt_SoundOff"];

    partial void OnIsSoundOnChanged(bool value)
    {
        SaveSettings();
        UpdateHunt(DateTimeOffset.Now);
    }

    partial void OnSelectedSignalChanged(SignalItemViewModel? value)
    {
        OnPropertyChanged(nameof(HasHuntTarget));
        if (value is not null)
        {
            _lostTargetId = null;
            _peak.Reset(value.Id);
        }
        UpdateHunt(DateTimeOffset.Now);
    }

    private void UpdateHunt(DateTimeOffset now)
    {
        var t = SelectedSignal;
        HuntLost = t is null && _lostTargetId is not null;
        if (t is null)
        {
            _beeper.Active = false;
            return;
        }

        var loc = Loc.Instance;
        var c = loc.Culture;

        Proximity = HuntMath.Proximity(t.SmoothedRssi, t.P1m);
        Heat = HuntMath.Heat(Proximity);
        HeatText = loc[$"Heat_{Heat}"];

        HuntSubText = string.Join("  ·  ", new[]
        {
            t.Address, t.Vendor, t.BandText, t.Channel > 0 ? $"ch {t.ChannelText}" : "", t.IsWifi ? t.PhyText : "",
        }.Where(s => !string.IsNullOrEmpty(s)));

        HuntTrendDirection = t.TrendDirection;
        if (t.Slope is not { } slope)
        {
            HuntTrendArrow = "•";
            HuntTrendText = loc["Hunt_Collecting"];
            HuntSlopeText = "";
        }
        else
        {
            HuntTrendArrow = t.TrendDirection switch { 1 => "▲", -1 => "▼", _ => "◆" };
            HuntTrendText = loc[t.TrendDirection switch { 1 => "Trend_Closer", -1 => "Trend_Further", _ => "Trend_Steady" }];
            HuntSlopeText = string.Format(c, "{0:+0.00;-0.00;0.00} {1}", slope, loc["Unit_DbPerSecond"]);
        }

        _peak.Update(t.Id, t.SmoothedRssi, t.P1m, now);
        HuntPeakText = _peak.PeakRssi is { } peak && _peak.PeakTime is { } at
            ? loc.Format("Hunt_PeakValue", Math.Round(peak), Math.Round((now - at).TotalSeconds))
            : "–";
        HuntModelText = loc.Format(t.IsCalibrated ? "Hunt_ModelCalibrated" : "Hunt_Model",
            Math.Round(t.P1m), _settings.Distance.PathLossExponent);

        if (t.IsBle)
        {
            // BLE rates vary a lot (watches: several per second, sleepy phones: every few seconds): show the measured one.
            var interval = HuntMath.UpdateInterval(t.History, now, TimeSpan.FromSeconds(20));
            HuntFastRate = interval is { TotalSeconds: <= 1.5 };
            HuntRateText = interval is { } i
                ? loc.Format("Hunt_RateBle", i.TotalSeconds < 10 ? Math.Round(i.TotalSeconds, 1) : Math.Round(i.TotalSeconds))
                : loc["Kind_Ble"];
        }
        else
        {
            HuntFastRate = t.IsConnected;
            HuntRateText = loc[t.IsConnected ? "Hunt_RateConnected" : "Hunt_RateScan"];
        }
        ShowConnectTip = t.IsWifi && !t.IsConnected;

        _beeper.Proximity = Proximity;
        _beeper.Active = IsSoundOn && CurrentPage == AppPage.Hunt && !IsPaused && t.AgeSeconds < 15;
    }

    /// <summary>Opens Hunt mode for the given signal (or the current selection).</summary>
    [RelayCommand]
    private void StartHunt(SignalItemViewModel? item)
    {
        if (item is not null) SelectedSignal = item;
        if (SelectedSignal is null) return;
        SelectedPageIndex = (int)AppPage.Hunt;
    }

    [RelayCommand]
    private void ToggleSound() => IsSoundOn = !IsSoundOn;

    [RelayCommand]
    private void ResetPeak()
    {
        _peak.Reset(SelectedSignal?.Id);
        UpdateHunt(DateTimeOffset.Now);
    }

    [RelayCommand]
    private void ScanNow() => _scanner.RequestWifiScan();

    /// <summary>Stores the current smoothed RSSI as this signal's RSSI at 1 m, after confirmation.</summary>
    [RelayCommand]
    private async Task CalibrateAsync()
    {
        if (SelectedSignal is not { } t) return;
        var loc = Loc.Instance;
        var rssi = Math.Round(t.SmoothedRssi);

        var box = new MessageBox
        {
            Title = loc["Hunt_CalibrateTitle"],
            Content = loc.Format("Hunt_CalibrateConfirm", t.DisplayName, rssi),
            PrimaryButtonText = loc["Hunt_CalibrateSave"],
            CloseButtonText = loc["Action_Cancel"],
        };
        if (await box.ShowDialogAsync() != MessageBoxResult.Primary) return;

        SetCalibration(t.Id, rssi);
    }

    [RelayCommand]
    private void ResetCalibration()
    {
        if (SelectedSignal is { } t) SetCalibration(t.Id, null);
    }

    private void SetCalibration(string id, double? p1m)
    {
        var map = new Dictionary<string, double>(_settings.Calibrations);
        if (p1m is { } v) map[id] = v;
        else map.Remove(id);
        _settings = _settings with { Calibrations = map };
        _store.Save(_settings);
        _peak.Reset(id); // the peak is relative to P1m; start fresh with the new reference
        Refresh();
    }
}

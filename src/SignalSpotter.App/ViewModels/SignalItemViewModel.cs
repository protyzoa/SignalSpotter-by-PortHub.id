using CommunityToolkit.Mvvm.ComponentModel;
using SignalSpotter.App.Localization;
using SignalSpotter.Core.Hunt;
using SignalSpotter.Core.Signals;

namespace SignalSpotter.App.ViewModels;

/// <summary>One row / blip. Updated in place from tracker snapshots so selection and sorting stay stable.</summary>
public sealed partial class SignalItemViewModel(string id, SignalKind kind) : ObservableObject
{
    /// <summary>Trend slope in dB/s over the hunt window, null while collecting data.</summary>
    public double? Slope { get; private set; }

    public string Id { get; } = id;
    public SignalKind Kind { get; } = kind;
    public bool IsWifi => Kind == SignalKind.Wifi;
    public bool IsBle => Kind == SignalKind.Ble;

    public SignalSnapshot? Snapshot { get; private set; }

    [ObservableProperty] private string _displayName = "";
    [ObservableProperty] private string _address = "";
    [ObservableProperty] private string _kindText = "";
    [ObservableProperty] private int _rssi;
    [ObservableProperty] private double _smoothedRssi;
    [ObservableProperty] private string _rssiText = "";
    [ObservableProperty] private string _smoothedText = "";
    [ObservableProperty] private string _peakText = "";
    [ObservableProperty] private double _signalLevel;
    [ObservableProperty] private double _distanceMeters;
    [ObservableProperty] private string _distanceText = "";
    [ObservableProperty] private string _bandText = "";
    [ObservableProperty] private int _channel;
    [ObservableProperty] private string _channelText = "";
    [ObservableProperty] private string _vendor = "";
    [ObservableProperty] private string _phyText = "";
    [ObservableProperty] private string _txPowerText = "";
    [ObservableProperty] private string _samplesText = "";
    [ObservableProperty] private double _ageSeconds;
    [ObservableProperty] private string _lastSeenText = "";
    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private bool _isRandomAddress;
    /// <summary>WiFi BSSID with the locally administered bit: private or virtual MAC, vendor unknowable.</summary>
    [ObservableProperty] private bool _isPrivateMac;

    /// <summary>IEEE vendor of <see cref="Address"/> ("" when none); the address never changes, so cached.</summary>
    private string? _macVendor;
    [ObservableProperty] private string _trendText = "";
    [ObservableProperty] private int _trendDirection;

    /// <summary>RSSI expected at 1 m used for this signal (calibrated or model default).</summary>
    [ObservableProperty] private double _p1m;
    [ObservableProperty] private bool _isCalibrated;

    /// <summary>Recent samples (raw + smoothed) for the hunt chart; a new list on every update.</summary>
    [ObservableProperty] private IReadOnlyList<RssiSample> _history = [];

    public void Update(SignalSnapshot s, DistanceSettings distance, double? calibratedP1m, DateTimeOffset now)
    {
        IsCalibrated = calibratedP1m.HasValue;
        P1m = calibratedP1m ?? DistanceModel.DefaultP1m(distance, s.Kind, s.Band, s.TxPower);
        Snapshot = s;
        History = s.History;
        var loc = Loc.Instance;
        var c = loc.Culture;

        // WiFi: manufacturer from the BSSID's IEEE prefix, unless it is a private/virtual (locally
        // administered) MAC. BLE: the advertised company ID, else the prefix of a public address.
        var macKind = MacVendors.Classify(s.Address);
        _macVendor ??= MacVendors.Lookup(s.Address) ?? "";
        var vendor = IsWifi
            ? _macVendor
            : BluetoothCompanies.TryGetName(s.CompanyId) ?? (s.IsRandomAddress ? "" : _macVendor);
        IsPrivateMac = IsWifi && macKind == MacAddressKind.LocallyAdministered;
        Vendor = vendor.Length > 0 ? vendor : IsPrivateMac ? loc["Vendor_Private"] : "";

        DisplayName = !string.IsNullOrEmpty(s.Name) ? s.Name
            : vendor.Length > 0 ? $"{vendor} · {loc[IsWifi ? "Signal_Hidden" : "Signal_NoName"]}"
            : loc[IsWifi ? "Signal_Hidden" : "Signal_NoName"];
        Address = s.Address;
        KindText = loc[IsWifi ? "Kind_Wifi" : "Kind_Ble"];

        Rssi = s.Rssi;
        SmoothedRssi = s.SmoothedRssi;
        RssiText = $"{s.Rssi} dBm";
        SmoothedText = string.Format(c, "{0:0.0} dBm", s.SmoothedRssi);
        PeakText = $"{s.PeakRssi} dBm";
        // -100 dBm → 0, -30 dBm → 1
        SignalLevel = Math.Clamp((s.SmoothedRssi + 100) / 70.0, 0, 1);

        DistanceMeters = DistanceModel.Estimate(s.SmoothedRssi, P1m, distance.PathLossExponent);
        DistanceText = DistanceMeters < 10
            ? string.Format(c, "≈ {0:0.0} m", DistanceMeters)
            : string.Format(c, "≈ {0:0} m", DistanceMeters);

        BandText = RadioMath.BandLabel(s.Band).Replace("2.4", 2.4.ToString(c));
        Channel = s.Channel;
        ChannelText = s.Channel > 0 ? s.Channel.ToString(c) : "–";
        PhyText = s.Phy ?? "";
        TxPowerText = s.TxPower is { } tx ? $"{tx} dBm" : "–";
        SamplesText = s.SampleCount.ToString("N0", c);
        IsConnected = s.IsConnected;
        IsRandomAddress = s.IsRandomAddress;

        AgeSeconds = Math.Max(0, (now - s.LastSeen).TotalSeconds);
        LastSeenText = AgeSeconds < 1.5 ? loc["Age_Now"] : loc.Format("Age_Seconds", Math.Round(AgeSeconds));

        var slope = HuntMath.TrendSlope(s.History, now);
        Slope = slope;
        TrendDirection = HuntMath.TrendDirection(slope);
        TrendText = slope is null ? "–"
            : string.Format(c, "{0} ({1:+0.0;-0.0} dB/s)",
                loc[TrendDirection switch { 1 => "Trend_Closer", -1 => "Trend_Further", _ => "Trend_Steady" }], slope);
    }

    /// <summary>Text the search box matches against.</summary>
    public bool Matches(string query) =>
        DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Address.Contains(query, StringComparison.OrdinalIgnoreCase)
        || Vendor.Contains(query, StringComparison.OrdinalIgnoreCase);
}

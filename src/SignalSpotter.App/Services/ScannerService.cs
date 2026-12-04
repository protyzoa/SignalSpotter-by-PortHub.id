using SignalSpotter.Core.Signals;
using SignalSpotter.Scanning;
using SignalSpotter.Scanning.Bluetooth;
using SignalSpotter.Scanning.Wifi;

namespace SignalSpotter.App.Services;

/// <summary>Owns the radio sources and feeds them into one <see cref="SignalTracker"/>.</summary>
public sealed class ScannerService : IAsyncDisposable
{
    private readonly ISignalSource[] _sources;
    private readonly WifiSource _wifi;

    /// <summary>Triggers a WiFi scan right away (results arrive a few seconds later).</summary>
    public void RequestWifiScan() => _wifi.RequestScan();

    public ScannerService(TrackerOptions options)
    {
        Tracker = new SignalTracker(options);
        _wifi = new WifiSource();
        Wifi = _wifi;
        Ble = new BleSource();
        _sources = [Wifi, Ble];
        foreach (var s in _sources)
        {
            s.Observed += Tracker.Ingest;
            s.StatusChanged += _ => StatusChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public SignalTracker Tracker { get; }
    public ISignalSource Wifi { get; }
    public ISignalSource Ble { get; }
    public bool IsRunning { get; private set; }

    /// <summary>Raised on a background thread when any source status changes.</summary>
    public event EventHandler? StatusChanged;

    public async Task StartAsync()
    {
        IsRunning = true;
        foreach (var s in _sources) await s.StartAsync();
    }

    public async Task StopAsync()
    {
        IsRunning = false;
        foreach (var s in _sources) await s.StopAsync();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var s in _sources) await s.DisposeAsync();
    }
}

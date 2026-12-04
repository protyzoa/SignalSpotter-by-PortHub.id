using SignalSpotter.Core.Signals;

namespace SignalSpotter.Scanning.Wifi;

/// <summary>
/// WiFi scanner. Triggers a scan every few seconds (Windows throttles this), reads the BSS list every
/// second and emits only entries whose host timestamp changed, and polls the RSSI of the connected AP
/// several times per second — that is the only AP whose RSSI updates quickly.
/// </summary>
public sealed class WifiSource : ISignalSource
{
    public static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(4);
    public static readonly TimeSpan ListInterval = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan ConnectionInterval = TimeSpan.FromMilliseconds(400);

    private readonly Dictionary<string, ulong> _lastHostTimestamp = new();
    private readonly Dictionary<string, BssEntry> _known = new();
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private volatile bool _scanRequested;

    /// <summary>Asks for a scan on the next poll instead of waiting for <see cref="ScanInterval"/>.</summary>
    public void RequestScan() => _scanRequested = true;

    public SignalKind Kind => SignalKind.Wifi;
    public SourceStatus Status { get; private set; } = SourceStatus.Stopped;
    public event Action<SignalObservation>? Observed;
    public event Action<SourceStatus>? StatusChanged;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_loop is not null) return Task.CompletedTask;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _loop = Task.Run(() => RunAsync(_cts.Token));
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        if (_cts is null || _loop is null) return;
        await _cts.CancelAsync();
        try { await _loop; } catch (OperationCanceledException) { }
        _cts.Dispose();
        _cts = null;
        _loop = null;
        SetStatus(SourceStatus.Stopped);
    }

    public ValueTask DisposeAsync() => new(StopAsync());

    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            SetStatus(new SourceStatus(SourceState.Starting));
            try
            {
                using var client = new WlanClient();
                await PollAsync(client, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (WlanException ex)
            {
                SetStatus(ex.NativeErrorCode switch
                {
                    WlanNative.ErrorAccessDenied => new SourceStatus(SourceState.AccessDenied, ErrorCode: ex.NativeErrorCode),
                    WlanNative.ErrorServiceNotActive => new SourceStatus(SourceState.Unavailable, ErrorCode: ex.NativeErrorCode),
                    0 => new SourceStatus(SourceState.Unavailable), // no WiFi interface
                    _ => new SourceStatus(SourceState.Error, ErrorCode: ex.NativeErrorCode, Detail: ex.Message),
                });
            }
            catch (DllNotFoundException)
            {
                SetStatus(new SourceStatus(SourceState.Unavailable, Detail: "wlanapi.dll"));
            }
            catch (Exception ex)
            {
                SetStatus(new SourceStatus(SourceState.Error, Detail: ex.Message));
            }

            // Retry: the user may enable Location access, plug in an adapter, or start the WLAN service.
            try { await Task.Delay(TimeSpan.FromSeconds(3), ct); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task PollAsync(WlanClient client, CancellationToken ct)
    {
        var lastScan = DateTimeOffset.MinValue;
        var lastList = DateTimeOffset.MinValue;
        string? connectedBssid = null;
        var running = false;

        using var timer = new PeriodicTimer(ConnectionInterval);
        do
        {
            var now = DateTimeOffset.Now;

            if (_scanRequested || now - lastScan >= ScanInterval)
            {
                _scanRequested = false;
                client.TriggerScan(); // best effort; failures surface through GetBssList
                lastScan = now;
            }

            var connection = client.GetConnection();
            connectedBssid = connection?.Bssid;

            if (now - lastList >= ListInterval)
            {
                lastList = now;
                foreach (var e in client.GetBssList())
                {
                    _known[e.Bssid] = e;
                    if (_lastHostTimestamp.TryGetValue(e.Bssid, out var seen) && seen == e.HostTimestamp)
                        continue; // no new beacon received since last read
                    _lastHostTimestamp[e.Bssid] = e.HostTimestamp;
                    if (e.Bssid == connectedBssid) continue; // the fast path below covers it
                    Emit(e, e.Rssi, WlanClient.FromHostTimestamp(e.HostTimestamp) ?? now, connected: false);
                }

                if (!running)
                {
                    running = true;
                    SetStatus(new SourceStatus(SourceState.Running, client.InterfaceName));
                }
            }

            if (connection is { } c)
            {
                var info = _known.GetValueOrDefault(c.Bssid, new BssEntry(c.Bssid, c.Ssid, c.Rssi, 0, "", 0));
                Emit(info with { Ssid = c.Ssid }, c.Rssi, now, connected: true);
            }
        }
        while (await timer.WaitForNextTickAsync(ct));
    }

    private void Emit(BssEntry e, int rssi, DateTimeOffset at, bool connected)
    {
        var (band, channel) = RadioMath.FromFrequency(e.FrequencyMHz);
        Observed?.Invoke(new SignalObservation("wifi:" + e.Bssid, SignalKind.Wifi, e.Bssid, e.Ssid, rssi, at)
        {
            Band = band,
            Channel = channel,
            FrequencyMHz = e.FrequencyMHz,
            Phy = e.Phy,
            IsConnected = connected,
        });
    }

    private void SetStatus(SourceStatus status)
    {
        if (status == Status) return;
        Status = status;
        StatusChanged?.Invoke(status);
    }
}

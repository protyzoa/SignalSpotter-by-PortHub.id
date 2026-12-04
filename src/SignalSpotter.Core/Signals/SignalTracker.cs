namespace SignalSpotter.Core.Signals;

/// <summary>Tracker behaviour knobs.</summary>
public sealed record TrackerOptions
{
    /// <summary>EMA weight of a new sample (0..1]; higher reacts faster, lower is steadier.</summary>
    public double SmoothingAlpha { get; init; } = 0.35;

    /// <summary>How long raw samples are kept per signal.</summary>
    public TimeSpan HistoryWindow { get; init; } = TimeSpan.FromSeconds(120);

    /// <summary>A WiFi network disappears after this long without a new sample.</summary>
    public TimeSpan WifiExpiry { get; init; } = TimeSpan.FromSeconds(45);

    /// <summary>A BLE device disappears after this long without an advertisement.</summary>
    public TimeSpan BleExpiry { get; init; } = TimeSpan.FromSeconds(20);
}

/// <summary>
/// Merges observations from all scanners into per-emitter state (smoothed RSSI, peak, history).
/// Thread-safe: scanners call <see cref="Ingest"/> from their own threads, the UI calls
/// <see cref="Snapshot"/> on a timer.
/// </summary>
public sealed class SignalTracker
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private TrackerOptions _options;

    public SignalTracker(TrackerOptions? options = null) => _options = options ?? new TrackerOptions();

    public TrackerOptions Options
    {
        get { lock (_gate) return _options; }
        set { lock (_gate) _options = value ?? throw new ArgumentNullException(nameof(value)); }
    }

    public void Ingest(SignalObservation o)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(o.Id, out var e))
            {
                e = new Entry(o);
                _entries.Add(o.Id, e);
            }
            e.Apply(o, _options);
        }
    }

    /// <summary>Drops expired signals and returns the current state of the rest.</summary>
    public IReadOnlyList<SignalSnapshot> Snapshot(DateTimeOffset now)
    {
        lock (_gate)
        {
            var result = new List<SignalSnapshot>(_entries.Count);
            List<string>? expired = null;
            foreach (var (id, e) in _entries)
            {
                var expiry = e.Kind == SignalKind.Ble ? _options.BleExpiry : _options.WifiExpiry;
                if (now - e.LastSeen > expiry)
                {
                    (expired ??= []).Add(id);
                    continue;
                }
                e.TrimHistory(now - _options.HistoryWindow);
                result.Add(e.ToSnapshot());
            }
            expired?.ForEach(id => _entries.Remove(id));
            return result;
        }
    }

    public void Clear()
    {
        lock (_gate) _entries.Clear();
    }

    private sealed class Entry(SignalObservation first)
    {
        private readonly Queue<RssiSample> _history = new();

        public SignalKind Kind { get; } = first.Kind;
        public DateTimeOffset LastSeen { get; private set; } = first.Timestamp;
        private readonly DateTimeOffset _firstSeen = first.Timestamp;
        private SignalObservation _last = first;
        private string _name = first.Name;
        private int? _txPower;
        private ushort? _companyId;
        private double _smoothed = first.Rssi;
        private int _peak = first.Rssi;
        private int _count;

        public void Apply(SignalObservation o, TrackerOptions opt)
        {
            // Smooth only real new samples; the first one seeds the average.
            _smoothed = _count == 0 ? o.Rssi : _smoothed + opt.SmoothingAlpha * (o.Rssi - _smoothed);
            _count++;
            _peak = Math.Max(_peak, o.Rssi);
            if (o.Timestamp > LastSeen) LastSeen = o.Timestamp;
            _history.Enqueue(new RssiSample(o.Timestamp, o.Rssi, _smoothed));

            // BLE names and TX power often arrive only in some packets (scan responses): keep the last known.
            if (!string.IsNullOrEmpty(o.Name)) _name = o.Name;
            _txPower = o.TxPower ?? _txPower;
            _companyId = o.CompanyId ?? _companyId;
            _last = o;
        }

        public void TrimHistory(DateTimeOffset cutoff)
        {
            while (_history.Count > 0 && _history.Peek().Time < cutoff) _history.Dequeue();
        }

        public SignalSnapshot ToSnapshot() => new()
        {
            Id = _last.Id,
            Kind = _last.Kind,
            Address = _last.Address,
            Name = _name,
            Band = _last.Band != RadioBand.Unknown ? _last.Band : (Kind == SignalKind.Ble ? RadioBand.Band24 : RadioBand.Unknown),
            Channel = _last.Channel,
            FrequencyMHz = _last.FrequencyMHz,
            Phy = _last.Phy,
            IsConnected = _last.IsConnected,
            TxPower = _txPower,
            CompanyId = _companyId,
            IsRandomAddress = _last.IsRandomAddress,
            Rssi = _last.Rssi,
            SmoothedRssi = _smoothed,
            PeakRssi = _peak,
            FirstSeen = _firstSeen,
            LastSeen = LastSeen,
            SampleCount = _count,
            History = _history.ToArray(),
        };
    }
}

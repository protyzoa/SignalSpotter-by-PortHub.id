namespace SignalSpotter.Core.Signals;

/// <summary>One RSSI sample in a signal's history, with the smoothed value right after it was applied.</summary>
public readonly record struct RssiSample(DateTimeOffset Time, int Rssi, double Smoothed = double.NaN);

/// <summary>Immutable, merged view of everything known about one emitter at a point in time.</summary>
public sealed record SignalSnapshot
{
    public required string Id { get; init; }
    public required SignalKind Kind { get; init; }
    public required string Address { get; init; }
    public string Name { get; init; } = "";
    public RadioBand Band { get; init; }
    public int Channel { get; init; }
    public int FrequencyMHz { get; init; }
    public string? Phy { get; init; }
    public bool IsConnected { get; init; }
    public int? TxPower { get; init; }
    public ushort? CompanyId { get; init; }
    public bool IsRandomAddress { get; init; }

    /// <summary>Most recent raw RSSI (dBm).</summary>
    public int Rssi { get; init; }

    /// <summary>Exponentially smoothed RSSI (dBm).</summary>
    public double SmoothedRssi { get; init; }

    /// <summary>Strongest raw RSSI seen since tracking started (dBm).</summary>
    public int PeakRssi { get; init; }

    public DateTimeOffset FirstSeen { get; init; }
    public DateTimeOffset LastSeen { get; init; }
    public int SampleCount { get; init; }

    /// <summary>Recent raw samples, oldest first.</summary>
    public IReadOnlyList<RssiSample> History { get; init; } = [];
}

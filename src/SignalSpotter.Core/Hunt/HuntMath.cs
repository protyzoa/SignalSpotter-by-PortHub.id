namespace SignalSpotter.Core.Hunt;

/// <summary>How close the hunted emitter feels, from coldest to hottest.</summary>
public enum HeatLevel
{
    VeryFar,
    Cold,
    Warm,
    Hot,
    VeryClose,
}

/// <summary>
/// Hunt-mode math (ported from Wi-Rad). Proximity is measured relative to the expected RSSI at 1 m,
/// so it is fair across bands and devices: 0 dB above P1m ≈ 1 m ≈ 100 %, 45 dB below ≈ 0 %.
/// </summary>
public static class HuntMath
{
    /// <summary>dB below P1m that maps to 0 % proximity.</summary>
    public const double ProximityRangeDb = 45;

    /// <summary>Slope (dB/s) above which the trend counts as "getting closer" / "moving away".</summary>
    public const double TrendThresholdDbPerSecond = 0.25;

    /// <summary>Window and minimum samples used for the hunt trend.</summary>
    public static readonly TimeSpan TrendWindow = TimeSpan.FromSeconds(12);
    public const int TrendMinSamples = 3;

    /// <summary>Wider window used when a slow emitter (scan-limited WiFi, sleepy phone) has too few recent samples.</summary>
    public static readonly TimeSpan TrendFallbackWindow = TimeSpan.FromSeconds(30);

    /// <summary>Trend slope in dB/s: the 12 s window, or the 30 s window when 12 s has too few samples.</summary>
    public static double? TrendSlope(IReadOnlyList<Signals.RssiSample> history, DateTimeOffset now) =>
        Signals.SignalTrend.SlopeDbPerSecond(history, now, TrendWindow, TrendMinSamples)
        ?? Signals.SignalTrend.SlopeDbPerSecond(history, now, TrendFallbackWindow, TrendMinSamples);

    /// <summary>Average time between samples over the last <paramref name="window"/>, or null with fewer than 3 samples.</summary>
    public static TimeSpan? UpdateInterval(IReadOnlyList<Signals.RssiSample> history, DateTimeOffset now, TimeSpan window)
    {
        var recent = history.Where(s => now - s.Time <= window).ToList();
        if (recent.Count < 3) return null;
        return (recent[^1].Time - recent[0].Time) / (recent.Count - 1);
    }

    /// <summary>Proximity 0..100 from a (smoothed) RSSI and the RSSI expected at 1 m.</summary>
    public static double Proximity(double rssi, double p1m) =>
        Math.Clamp(100 + (rssi - p1m) * (100 / ProximityRangeDb), 0, 100);

    public static HeatLevel Heat(double proximity) => proximity switch
    {
        >= 85 => HeatLevel.VeryClose,
        >= 68 => HeatLevel.Hot,
        >= 50 => HeatLevel.Warm,
        >= 30 => HeatLevel.Cold,
        _ => HeatLevel.VeryFar,
    };

    /// <summary>-1 moving away, 0 steady / unknown, +1 getting closer.</summary>
    public static int TrendDirection(double? slopeDbPerSecond) => slopeDbPerSecond switch
    {
        > TrendThresholdDbPerSecond => 1,
        < -TrendThresholdDbPerSecond => -1,
        _ => 0,
    };

    /// <summary>Detector beep: faster and higher the closer you are.</summary>
    public static (TimeSpan Interval, double FrequencyHz) Beep(double proximity)
    {
        var p = Math.Clamp(proximity / 100, 0, 1);
        return (TimeSpan.FromMilliseconds(1400 - p * 1300), 380 + p * 1100);
    }
}

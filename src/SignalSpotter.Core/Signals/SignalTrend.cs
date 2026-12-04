namespace SignalSpotter.Core.Signals;

/// <summary>"Getting closer / further" analysis from recent RSSI samples.</summary>
public static class SignalTrend
{
    /// <summary>
    /// Least-squares slope of RSSI over the last <paramref name="window"/>, in dB per second.
    /// Positive = signal getting stronger (closer). Null when there are too few samples.
    /// </summary>
    public static double? SlopeDbPerSecond(IReadOnlyList<RssiSample> history, DateTimeOffset now, TimeSpan window, int minSamples = 4)
    {
        var from = now - window;
        double n = 0, sx = 0, sy = 0, sxx = 0, sxy = 0;
        foreach (var s in history)
        {
            if (s.Time < from) continue;
            var x = (s.Time - from).TotalSeconds;
            n++; sx += x; sy += s.Rssi; sxx += x * x; sxy += x * s.Rssi;
        }
        if (n < minSamples) return null;
        var denom = n * sxx - sx * sx;
        if (Math.Abs(denom) < 1e-9) return null;
        return (n * sxy - sx * sy) / denom;
    }
}

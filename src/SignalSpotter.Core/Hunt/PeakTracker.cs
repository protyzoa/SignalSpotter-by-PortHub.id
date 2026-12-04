namespace SignalSpotter.Core.Hunt;

/// <summary>
/// Strongest signal seen during one hunt (resets when the target changes). Compared relative to P1m,
/// so recalibrating mid-hunt does not create a fake peak.
/// </summary>
public sealed class PeakTracker
{
    public string? TargetId { get; private set; }
    public double? PeakRssi { get; private set; }
    public DateTimeOffset? PeakTime { get; private set; }
    private double _peakRelative = double.NegativeInfinity;

    /// <summary>Feeds the current smoothed RSSI; returns true when a new peak was set.</summary>
    public bool Update(string targetId, double rssi, double p1m, DateTimeOffset now)
    {
        if (targetId != TargetId) Reset(targetId);
        var relative = rssi - p1m;
        if (relative <= _peakRelative) return false;
        _peakRelative = relative;
        PeakRssi = rssi;
        PeakTime = now;
        return true;
    }

    public void Reset(string? targetId = null)
    {
        TargetId = targetId;
        PeakRssi = null;
        PeakTime = null;
        _peakRelative = double.NegativeInfinity;
    }
}

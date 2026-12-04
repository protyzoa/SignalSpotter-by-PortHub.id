namespace SignalSpotter.Core.Signals;

/// <summary>Tunable parameters of the log-distance path-loss model.</summary>
public sealed record DistanceSettings
{
    /// <summary>Path-loss exponent n: 2 = open space, 3 = office with partitions, 4 = concrete walls.</summary>
    public double PathLossExponent { get; init; } = 3.0;

    /// <summary>Expected RSSI at 1 m for a 2.4 GHz access point.</summary>
    public double WifiP1m24 { get; init; } = -40;

    /// <summary>Expected RSSI at 1 m for a 5 GHz access point.</summary>
    public double WifiP1m5 { get; init; } = -46;

    /// <summary>Expected RSSI at 1 m for a 6 GHz access point.</summary>
    public double WifiP1m6 { get; init; } = -50;

    /// <summary>Expected RSSI at 1 m for a BLE device that does not advertise its TX power.</summary>
    public double BleP1m { get; init; } = -59;
}

/// <summary>
/// Estimates distance from RSSI with the log-distance path-loss model:
/// <c>d = 10 ^ ((P1m − RSSI) / (10 · n))</c>.
/// RSSI fluctuates ±5 dB indoors, so treat the result as an indication, not a measurement.
/// </summary>
public static class DistanceModel
{
    public const double MinMeters = 0.1;
    public const double MaxMeters = 200;

    /// <summary>
    /// Free-space path loss at 1 m on 2.4 GHz (~40 dB) plus a little body/antenna loss. Used to turn an
    /// advertised BLE TX power into an expected RSSI at 1 m.
    /// </summary>
    public const double BleTxTo1mLossDb = 41;

    /// <summary>The RSSI expected at 1 m for this signal, before any per-device calibration.</summary>
    public static double DefaultP1m(DistanceSettings s, SignalKind kind, RadioBand band, int? txPower) =>
        kind switch
        {
            SignalKind.Ble when txPower is { } tx => tx - BleTxTo1mLossDb,
            SignalKind.Ble => s.BleP1m,
            _ => band switch
            {
                RadioBand.Band5 => s.WifiP1m5,
                RadioBand.Band6 => s.WifiP1m6,
                _ => s.WifiP1m24,
            },
        };

    /// <summary>Distance in meters for an RSSI, given the RSSI at 1 m and the exponent n.</summary>
    public static double Estimate(double rssi, double p1m, double exponent)
    {
        if (exponent <= 0) throw new ArgumentOutOfRangeException(nameof(exponent));
        var d = Math.Pow(10, (p1m - rssi) / (10 * exponent));
        return Math.Clamp(d, MinMeters, MaxMeters);
    }

    /// <summary>Convenience overload that picks P1m from the settings (or a calibration override).</summary>
    public static double Estimate(DistanceSettings s, SignalSnapshot signal, double? calibratedP1m = null) =>
        Estimate(signal.SmoothedRssi,
                 calibratedP1m ?? DefaultP1m(s, signal.Kind, signal.Band, signal.TxPower),
                 s.PathLossExponent);
}

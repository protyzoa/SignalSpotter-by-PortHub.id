using SignalSpotter.Core.Signals;

namespace SignalSpotter.Core.Tests;

public class DistanceModelTests
{
    [Fact]
    public void Rssi_equal_to_P1m_is_one_meter()
    {
        Assert.Equal(1.0, DistanceModel.Estimate(-40, -40, 3), 6);
    }

    [Theory]
    [InlineData(-70, -40, 3.0, 10.0)]   // 30 dB weaker with n=3 → 10 m
    [InlineData(-60, -40, 2.0, 10.0)]   // 20 dB weaker with n=2 → 10 m
    [InlineData(-46, -40, 3.0, 1.5849)] // 6 dB → 10^(0.2)
    public void Follows_log_distance_model(double rssi, double p1m, double n, double expected)
    {
        Assert.Equal(expected, DistanceModel.Estimate(rssi, p1m, n), 3);
    }

    [Fact]
    public void Result_is_clamped()
    {
        Assert.Equal(DistanceModel.MaxMeters, DistanceModel.Estimate(-200, -40, 2));
        Assert.Equal(DistanceModel.MinMeters, DistanceModel.Estimate(0, -40, 4));
    }

    [Fact]
    public void Exponent_must_be_positive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DistanceModel.Estimate(-50, -40, 0));
    }

    [Fact]
    public void Default_P1m_depends_on_band_and_ble_tx_power()
    {
        var s = new DistanceSettings();
        Assert.Equal(s.WifiP1m24, DistanceModel.DefaultP1m(s, SignalKind.Wifi, RadioBand.Band24, null));
        Assert.Equal(s.WifiP1m5, DistanceModel.DefaultP1m(s, SignalKind.Wifi, RadioBand.Band5, null));
        Assert.Equal(s.WifiP1m6, DistanceModel.DefaultP1m(s, SignalKind.Wifi, RadioBand.Band6, null));
        Assert.Equal(s.BleP1m, DistanceModel.DefaultP1m(s, SignalKind.Ble, RadioBand.Band24, null));
        Assert.Equal(4 - DistanceModel.BleTxTo1mLossDb, DistanceModel.DefaultP1m(s, SignalKind.Ble, RadioBand.Band24, 4));
    }

    [Fact]
    public void Calibration_overrides_default_P1m()
    {
        var s = new DistanceSettings { PathLossExponent = 2 };
        var snap = new SignalSnapshot { Id = "x", Kind = SignalKind.Wifi, Address = "x", Band = RadioBand.Band24, SmoothedRssi = -50 };
        Assert.Equal(1.0, DistanceModel.Estimate(s, snap, calibratedP1m: -50), 6);
        Assert.Equal(Math.Pow(10, 0.5), DistanceModel.Estimate(s, snap), 6); // default -40 → 10 dB → 10^(10/20)
    }
}

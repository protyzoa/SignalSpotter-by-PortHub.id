using SignalSpotter.Core.Signals;

namespace SignalSpotter.Core.Tests;

public class SignalTrackerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    private static SignalObservation Wifi(int rssi, double atSeconds, string name = "Office") =>
        new("wifi:aa", SignalKind.Wifi, "aa", name, rssi, T0.AddSeconds(atSeconds)) { Band = RadioBand.Band5, Channel = 36 };

    private static SignalObservation Ble(int rssi, double atSeconds, string name = "") =>
        new("ble:bb", SignalKind.Ble, "bb", name, rssi, T0.AddSeconds(atSeconds));

    [Fact]
    public void First_sample_seeds_the_average_then_ema_applies()
    {
        var t = new SignalTracker(new TrackerOptions { SmoothingAlpha = 0.5 });
        t.Ingest(Wifi(-60, 0));
        t.Ingest(Wifi(-40, 1));

        var s = Assert.Single(t.Snapshot(T0.AddSeconds(1)));
        Assert.Equal(-50, s.SmoothedRssi, 6);
        Assert.Equal(-40, s.Rssi);
        Assert.Equal(-40, s.PeakRssi);
        Assert.Equal(2, s.SampleCount);
        Assert.Equal(2, s.History.Count);
        Assert.Equal(-60, s.History[0].Smoothed, 6);
        Assert.Equal(-50, s.History[1].Smoothed, 6);
        Assert.Equal(RadioBand.Band5, s.Band);
    }

    [Fact]
    public void Peak_is_kept_when_signal_weakens()
    {
        var t = new SignalTracker();
        t.Ingest(Wifi(-45, 0));
        t.Ingest(Wifi(-70, 1));
        Assert.Equal(-45, t.Snapshot(T0.AddSeconds(1))[0].PeakRssi);
    }

    [Fact]
    public void Ble_name_and_tx_power_survive_packets_without_them()
    {
        var t = new SignalTracker();
        t.Ingest(Ble(-60, 0, "Watch") with { TxPower = 4, CompanyId = 0x004C });
        t.Ingest(Ble(-61, 1));

        var s = t.Snapshot(T0.AddSeconds(1))[0];
        Assert.Equal("Watch", s.Name);
        Assert.Equal(4, s.TxPower);
        Assert.Equal((ushort)0x004C, s.CompanyId);
        Assert.Equal(RadioBand.Band24, s.Band); // BLE is always 2.4 GHz
    }

    [Fact]
    public void Signals_expire_per_kind()
    {
        var t = new SignalTracker(new TrackerOptions { WifiExpiry = TimeSpan.FromSeconds(45), BleExpiry = TimeSpan.FromSeconds(20) });
        t.Ingest(Wifi(-50, 0));
        t.Ingest(Ble(-50, 0));

        Assert.Equal(2, t.Snapshot(T0.AddSeconds(15)).Count);
        Assert.Equal(SignalKind.Wifi, Assert.Single(t.Snapshot(T0.AddSeconds(30))).Kind);
        Assert.Empty(t.Snapshot(T0.AddSeconds(60)));
    }

    [Fact]
    public void History_is_trimmed_to_the_window()
    {
        var t = new SignalTracker(new TrackerOptions { HistoryWindow = TimeSpan.FromSeconds(10), WifiExpiry = TimeSpan.FromMinutes(5) });
        for (var i = 0; i <= 30; i++) t.Ingest(Wifi(-50, i));

        var s = t.Snapshot(T0.AddSeconds(30))[0];
        Assert.All(s.History, h => Assert.True(h.Time >= T0.AddSeconds(20)));
        Assert.Equal(11, s.History.Count);
        Assert.Equal(31, s.SampleCount);
    }

    [Fact]
    public void Ingest_is_thread_safe()
    {
        var t = new SignalTracker();
        Parallel.For(0, 2000, i =>
            t.Ingest(new SignalObservation($"ble:{i % 50}", SignalKind.Ble, $"{i % 50}", "", -60, T0)));
        Assert.Equal(50, t.Snapshot(T0).Count);
    }
}

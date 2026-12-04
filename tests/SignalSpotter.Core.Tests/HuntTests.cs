using SignalSpotter.Core.Hunt;

namespace SignalSpotter.Core.Tests;

public class HuntTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(-40, -40, 100)]  // at P1m = 1 m
    [InlineData(-30, -40, 100)]  // stronger than 1 m is clamped
    [InlineData(-85, -40, 0)]    // 45 dB below
    [InlineData(-62.5, -40, 50)] // halfway
    public void Proximity_is_relative_to_P1m(double rssi, double p1m, double expected)
    {
        Assert.Equal(expected, HuntMath.Proximity(rssi, p1m), 6);
    }

    [Theory]
    [InlineData(100, HeatLevel.VeryClose)]
    [InlineData(85, HeatLevel.VeryClose)]
    [InlineData(84.9, HeatLevel.Hot)]
    [InlineData(68, HeatLevel.Hot)]
    [InlineData(50, HeatLevel.Warm)]
    [InlineData(30, HeatLevel.Cold)]
    [InlineData(29.9, HeatLevel.VeryFar)]
    public void Heat_levels_follow_wi_rad_thresholds(double proximity, HeatLevel expected)
    {
        Assert.Equal(expected, HuntMath.Heat(proximity));
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData(0.1, 0)]
    [InlineData(-0.2, 0)]
    [InlineData(0.5, 1)]
    [InlineData(-1.0, -1)]
    public void Trend_direction_uses_threshold(double? slope, int expected)
    {
        Assert.Equal(expected, HuntMath.TrendDirection(slope));
    }

    [Fact]
    public void Trend_falls_back_to_30s_window_for_slow_emitters()
    {
        // One sample every 7 s, 7 dB stronger each time: only 2 samples in 12 s, 5 in 30 s.
        var history = Enumerable.Range(0, 5)
            .Select(i => new Signals.RssiSample(T0.AddSeconds(i * 7), -80 + 7 * i)).ToList();
        var now = T0.AddSeconds(28);
        Assert.Null(Signals.SignalTrend.SlopeDbPerSecond(history, now, HuntMath.TrendWindow, HuntMath.TrendMinSamples));
        Assert.Equal(1.0, HuntMath.TrendSlope(history, now)!.Value, 6);
    }

    [Fact]
    public void Update_interval_is_average_gap_between_recent_samples()
    {
        var history = Enumerable.Range(0, 11)
            .Select(i => new Signals.RssiSample(T0.AddSeconds(i * 0.5), -60)).ToList();
        Assert.Equal(TimeSpan.FromSeconds(0.5), HuntMath.UpdateInterval(history, T0.AddSeconds(5), TimeSpan.FromSeconds(20)));
        Assert.Null(HuntMath.UpdateInterval(history.Take(2).ToList(), T0.AddSeconds(5), TimeSpan.FromSeconds(20)));
    }

    [Fact]
    public void Beep_gets_faster_and_higher_when_closer()
    {
        var far = HuntMath.Beep(0);
        var near = HuntMath.Beep(100);
        Assert.Equal(TimeSpan.FromMilliseconds(1400), far.Interval);
        Assert.Equal(TimeSpan.FromMilliseconds(100), near.Interval);
        Assert.Equal(380, far.FrequencyHz, 6);
        Assert.Equal(1480, near.FrequencyHz, 6);
    }

    [Fact]
    public void Peak_tracker_keeps_strongest_and_resets_on_new_target()
    {
        var p = new PeakTracker();
        Assert.True(p.Update("a", -60, -40, T0));
        Assert.True(p.Update("a", -50, -40, T0.AddSeconds(1)));
        Assert.False(p.Update("a", -55, -40, T0.AddSeconds(2)));
        Assert.Equal(-50, p.PeakRssi);
        Assert.Equal(T0.AddSeconds(1), p.PeakTime);

        Assert.True(p.Update("b", -80, -40, T0.AddSeconds(3)));
        Assert.Equal("b", p.TargetId);
        Assert.Equal(-80, p.PeakRssi);
    }

    [Fact]
    public void Peak_is_relative_so_recalibration_does_not_fake_a_peak()
    {
        var p = new PeakTracker();
        p.Update("a", -50, -40, T0);           // 10 dB below P1m
        Assert.False(p.Update("a", -49, -30, T0.AddSeconds(1))); // stronger RSSI but 19 dB below new P1m
        Assert.Equal(-50, p.PeakRssi);
    }
}

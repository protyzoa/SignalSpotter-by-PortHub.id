using SignalSpotter.Core.Radar;
using SignalSpotter.Core.Signals;

namespace SignalSpotter.Core.Tests;

public class RadioAndRadarMathTests
{
    [Theory]
    [InlineData(2412, RadioBand.Band24, 1)]
    [InlineData(2437, RadioBand.Band24, 6)]
    [InlineData(2484, RadioBand.Band24, 14)]
    [InlineData(5180, RadioBand.Band5, 36)]
    [InlineData(5785, RadioBand.Band5, 157)]
    [InlineData(5955, RadioBand.Band6, 1)]
    [InlineData(900, RadioBand.Unknown, 0)]
    public void Frequency_maps_to_band_and_channel(int mhz, RadioBand band, int channel)
    {
        Assert.Equal((band, channel), RadioMath.FromFrequency(mhz));
    }

    [Fact]
    public void Formats_addresses()
    {
        Assert.Equal("90:17:ac:76:af:20", RadioMath.FormatMac([0x90, 0x17, 0xac, 0x76, 0xaf, 0x20]));
        Assert.Equal("aa:bb:cc:dd:ee:ff", RadioMath.FormatBluetoothAddress(0xAABBCCDDEEFF));
    }

    [Fact]
    public void Radius_is_log_scaled_and_clamped()
    {
        Assert.Equal(0, RadarMath.NormalizedRadius(0.5));
        Assert.Equal(0, RadarMath.NormalizedRadius(1));
        Assert.Equal(1, RadarMath.NormalizedRadius(60));
        Assert.Equal(1, RadarMath.NormalizedRadius(500));
        Assert.Equal(0.5, RadarMath.NormalizedRadius(10, 1, 100), 6);
    }

    [Theory]
    [InlineData(60, -1, 40)]
    [InlineData(60, 1, 100)]
    [InlineData(60, 0, 60)]
    [InlineData(3, -1, 3)]     // clamped at the closest zoom
    [InlineData(200, 1, 200)]  // and at the widest
    [InlineData(55, -2, 20)]   // an odd value snaps to the nearest level first
    [InlineData(7.5, 1, 20)]
    public void Zoom_steps_through_levels(double current, int steps, double expected) =>
        Assert.Equal(expected, RadarMath.Zoom(current, steps));

    [Fact]
    public void Rings_end_at_the_range()
    {
        Assert.Equal([1, 2, 5, 10, 20, 40, 60], RadarMath.RingDistances(1, 60));
        Assert.Equal([1, 2, 3], RadarMath.RingDistances(1, 3));
        Assert.Equal([1, 2, 5, 10, 20, 40, 100, 200], RadarMath.RingDistances(1, 200));
        // While animating between levels no ring crowds the outer edge.
        Assert.Equal([1, 2, 5, 10, 20, 47], RadarMath.RingDistances(1, 47));
    }

    [Fact]
    public void Angle_is_stable_and_in_range()
    {
        var a = RadarMath.StableAngle("wifi:90:17:ac:76:af:20");
        Assert.Equal(a, RadarMath.StableAngle("wifi:90:17:ac:76:af:20"));
        Assert.InRange(a, 0, 2 * Math.PI);
        Assert.NotEqual(a, RadarMath.StableAngle("wifi:90:17:ac:76:ae:dc"));
    }

    [Fact]
    public void Trend_slope_is_positive_when_getting_stronger()
    {
        var t0 = DateTimeOffset.UnixEpoch;
        var history = Enumerable.Range(0, 10).Select(i => new RssiSample(t0.AddSeconds(i), -80 + 2 * i)).ToList();
        var slope = SignalTrend.SlopeDbPerSecond(history, t0.AddSeconds(9), TimeSpan.FromSeconds(12));
        Assert.NotNull(slope);
        Assert.Equal(2.0, slope!.Value, 6);
        Assert.Null(SignalTrend.SlopeDbPerSecond(history.Take(2).ToList(), t0.AddSeconds(9), TimeSpan.FromSeconds(12)));
    }

    [Fact]
    public void Known_company_ids_have_names()
    {
        Assert.Equal("Apple", BluetoothCompanies.TryGetName(0x004C));
        Assert.Null(BluetoothCompanies.TryGetName(0xFFFE));
        Assert.Null(BluetoothCompanies.TryGetName(null));
    }
}

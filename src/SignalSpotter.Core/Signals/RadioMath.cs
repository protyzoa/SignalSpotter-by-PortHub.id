namespace SignalSpotter.Core.Signals;

/// <summary>Frequency / channel / address helpers.</summary>
public static class RadioMath
{
    /// <summary>Maps a WiFi center frequency (MHz) to its band and channel number.</summary>
    public static (RadioBand Band, int Channel) FromFrequency(int mhz) => mhz switch
    {
        2484 => (RadioBand.Band24, 14),
        >= 2400 and < 2500 => (RadioBand.Band24, (mhz - 2407) / 5),
        >= 5000 and < 5925 => (RadioBand.Band5, (mhz - 5000) / 5),
        >= 5925 and < 7200 => (RadioBand.Band6, (mhz - 5950) / 5),
        _ => (RadioBand.Unknown, 0),
    };

    /// <summary>Formats 6 address bytes as "aa:bb:cc:dd:ee:ff".</summary>
    public static string FormatMac(ReadOnlySpan<byte> bytes) =>
        string.Join(':', bytes.ToArray().Select(b => b.ToString("x2")));

    /// <summary>Formats a 48-bit Bluetooth address (as WinRT gives it) as "aa:bb:cc:dd:ee:ff".</summary>
    public static string FormatBluetoothAddress(ulong address)
    {
        Span<byte> bytes = stackalloc byte[6];
        for (var i = 0; i < 6; i++)
            bytes[5 - i] = (byte)(address >> (8 * i));
        return FormatMac(bytes);
    }

    /// <summary>Human label for a band, e.g. "2.4 GHz".</summary>
    public static string BandLabel(RadioBand band) => band switch
    {
        RadioBand.Band24 => "2.4 GHz",
        RadioBand.Band5 => "5 GHz",
        RadioBand.Band6 => "6 GHz",
        _ => "",
    };
}

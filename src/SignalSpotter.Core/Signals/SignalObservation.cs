namespace SignalSpotter.Core.Signals;

/// <summary>What kind of radio emitted a signal.</summary>
public enum SignalKind
{
    Wifi,
    Ble,
}

/// <summary>Frequency band of a signal (BLE is always 2.4 GHz).</summary>
public enum RadioBand
{
    Unknown,
    Band24,
    Band5,
    Band6,
}

/// <summary>
/// One raw reading of one emitter, produced by a scanner. Immutable; the tracker merges
/// successive observations of the same <see cref="Id"/> into a <see cref="SignalSnapshot"/>.
/// </summary>
/// <param name="Id">Stable key, unique across kinds (e.g. "wifi:aa:bb:..", "ble:aa:bb:..").</param>
/// <param name="Kind">Radio type.</param>
/// <param name="Address">MAC / BSSID / Bluetooth address, lower-case, colon separated.</param>
/// <param name="Name">SSID or advertised BLE name; empty when unknown or hidden.</param>
/// <param name="Rssi">Received signal strength in dBm.</param>
/// <param name="Timestamp">When the radio actually received the signal.</param>
public sealed record SignalObservation(
    string Id,
    SignalKind Kind,
    string Address,
    string Name,
    int Rssi,
    DateTimeOffset Timestamp)
{
    public RadioBand Band { get; init; } = RadioBand.Unknown;

    /// <summary>Channel number (WiFi) or 0 when unknown.</summary>
    public int Channel { get; init; }

    /// <summary>Center frequency in MHz, or 0 when unknown.</summary>
    public int FrequencyMHz { get; init; }

    /// <summary>WiFi PHY standard, e.g. "802.11ax".</summary>
    public string? Phy { get; init; }

    /// <summary>True when this laptop is currently associated with this access point.</summary>
    public bool IsConnected { get; init; }

    /// <summary>Advertised transmit power in dBm (BLE), when present.</summary>
    public int? TxPower { get; init; }

    /// <summary>Bluetooth SIG company identifier from manufacturer data (BLE).</summary>
    public ushort? CompanyId { get; init; }

    /// <summary>True for BLE random (privacy) addresses, which rotate every few minutes.</summary>
    public bool IsRandomAddress { get; init; }
}

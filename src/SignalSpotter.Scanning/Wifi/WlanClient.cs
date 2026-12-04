using System.ComponentModel;
using System.Runtime.InteropServices;
using SignalSpotter.Core.Signals;
using static SignalSpotter.Scanning.Wifi.WlanNative;

namespace SignalSpotter.Scanning.Wifi;

/// <summary>One BSS (access point radio) as reported by Windows.</summary>
internal readonly record struct BssEntry(
    string Bssid,
    string Ssid,
    int Rssi,
    int FrequencyMHz,
    string Phy,
    ulong HostTimestamp);

/// <summary>The access point the adapter is currently associated with.</summary>
internal readonly record struct WlanConnection(string Bssid, string Ssid, int Rssi);

/// <summary>Thrown for Native WiFi API failures, carrying the Win32 error code.</summary>
internal sealed class WlanException(string api, int code) : Win32Exception(code, $"{api} failed ({code})")
{
    public string Api { get; } = api;
}

/// <summary>Safe wrapper over a wlanapi client handle bound to the first WiFi interface.</summary>
internal sealed unsafe class WlanClient : IDisposable
{
    private static readonly Dictionary<int, string> PhyNames = new()
    {
        [1] = "FHSS", [2] = "DSSS", [3] = "IR", [4] = "802.11a", [5] = "802.11b", [6] = "802.11g",
        [7] = "802.11n", [8] = "802.11ac", [9] = "802.11ad", [10] = "802.11ax", [11] = "802.11be",
    };

    private nint _handle;
    private readonly Guid _interface;

    public string InterfaceName { get; }

    public WlanClient()
    {
        Check(WlanOpenHandle(ClientVersion2, 0, out _, out _handle), nameof(WlanOpenHandle));
        try
        {
            (_interface, InterfaceName) = FirstInterface();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private (Guid, string) FirstInterface()
    {
        Check(WlanEnumInterfaces(_handle, 0, out var list), nameof(WlanEnumInterfaces));
        try
        {
            var header = (WlanInterfaceInfoListHeader*)list;
            if (header->NumberOfItems == 0)
                throw new WlanException(nameof(WlanEnumInterfaces), 0) { };
            var first = (WlanInterfaceInfo*)((byte*)list + sizeof(WlanInterfaceInfoListHeader));
            var name = new string(first->Description);
            return (first->InterfaceGuid, name);
        }
        finally
        {
            WlanFreeMemory(list);
        }
    }

    /// <summary>Asks the driver for a fresh scan; results show up in <see cref="GetBssList"/> a few seconds later.</summary>
    public int TriggerScan() => WlanScan(_handle, in _interface, 0, 0, 0);

    /// <summary>Reads the cached BSS list. Requires Location access on Windows 11 24H2+.</summary>
    public List<BssEntry> GetBssList()
    {
        Check(WlanGetNetworkBssList(_handle, in _interface, 0, Dot11BssTypeAny, false, 0, out var list), nameof(WlanGetNetworkBssList));
        try
        {
            var header = (WlanBssListHeader*)list;
            var count = (int)header->NumberOfItems;
            var entries = (WlanBssEntry*)((byte*)list + 8);
            var result = new List<BssEntry>(count);
            for (var i = 0; i < count; i++)
            {
                var e = &entries[i];
                result.Add(new BssEntry(
                    ReadMac(e->Bssid),
                    ReadSsid(e->Ssid),
                    e->Rssi,
                    (int)(e->ChCenterFrequencyKHz / 1000),
                    PhyNames.GetValueOrDefault(e->PhyType, e->PhyType.ToString()),
                    e->HostTimestamp));
            }
            return result;
        }
        finally
        {
            WlanFreeMemory(list);
        }
    }

    /// <summary>The current association with its fast-updating RSSI, or null when not connected.</summary>
    public WlanConnection? GetConnection()
    {
        if (WlanQueryInterface(_handle, in _interface, OpcodeCurrentConnection, 0, out _, out var data, 0) != ErrorSuccess)
            return null;
        string bssid, ssid;
        uint quality;
        try
        {
            var ca = (WlanConnectionAttributes*)data;
            if (ca->State != WlanInterfaceStateConnected) return null;
            bssid = ReadMac(ca->Association.Bssid);
            ssid = ReadSsid(ca->Association.Ssid);
            quality = ca->Association.SignalQuality;
        }
        finally
        {
            WlanFreeMemory(data);
        }

        int rssi;
        if (WlanQueryInterface(_handle, in _interface, OpcodeRssi, 0, out _, out var r, 0) == ErrorSuccess)
        {
            rssi = *(int*)r;
            WlanFreeMemory(r);
        }
        else
        {
            rssi = (int)(quality / 2) - 100; // Windows' documented quality↔dBm mapping
        }
        return new WlanConnection(bssid, ssid, rssi);
    }

    private static void Check(int rc, string api)
    {
        if (rc != ErrorSuccess) throw new WlanException(api, rc);
    }

    public void Dispose()
    {
        if (_handle != 0)
        {
            WlanCloseHandle(_handle, 0);
            _handle = 0;
        }
    }

    /// <summary>Converts a BSS host timestamp (FILETIME ticks) to a time, or null if implausible.</summary>
    public static DateTimeOffset? FromHostTimestamp(ulong ticks)
    {
        if (ticks == 0 || ticks > (ulong)DateTime.MaxValue.ToFileTimeUtc()) return null;
        return DateTimeOffset.FromFileTime((long)ticks);
    }

    public static (RadioBand Band, int Channel) Band(int mhz) => RadioMath.FromFrequency(mhz);

    static WlanClient()
    {
        // Guard against silent layout mistakes in the hand-written structs.
        System.Diagnostics.Debug.Assert(Marshal.SizeOf<WlanBssEntry>() == 360, "WLAN_BSS_ENTRY must be 360 bytes");
    }
}

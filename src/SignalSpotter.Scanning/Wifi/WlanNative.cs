using System.Runtime.InteropServices;

namespace SignalSpotter.Scanning.Wifi;

/// <summary>Minimal P/Invoke surface of the Windows Native WiFi API (wlanapi.dll).</summary>
internal static unsafe partial class WlanNative
{
    public const uint ClientVersion2 = 2;
    public const int Dot11BssTypeAny = 3;
    public const int WlanInterfaceStateConnected = 1;

    public const int OpcodeCurrentConnection = 7;
    public const int OpcodeRssi = 0x10000102;

    public const int ErrorSuccess = 0;
    public const int ErrorAccessDenied = 5;
    public const int ErrorServiceNotActive = 1062;

    [StructLayout(LayoutKind.Sequential)]
    public struct Dot11Ssid
    {
        public uint Length;
        public fixed byte Ssid[32];
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WlanInterfaceInfo
    {
        public Guid InterfaceGuid;
        public fixed char Description[256];
        public int State;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WlanInterfaceInfoListHeader
    {
        public uint NumberOfItems;
        public uint Index;
        // WlanInterfaceInfo[NumberOfItems] follows.
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WlanRateSet
    {
        public uint RateSetLength;
        public fixed ushort RateSet[126];
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WlanBssEntry
    {
        public Dot11Ssid Ssid;
        public uint PhyId;
        public fixed byte Bssid[6];
        public int BssType;
        public int PhyType;
        public int Rssi;
        public uint LinkQuality;
        public byte InRegDomain;
        public ushort BeaconPeriod;
        public ulong Timestamp;
        public ulong HostTimestamp;
        public ushort CapabilityInformation;
        public uint ChCenterFrequencyKHz;
        public WlanRateSet RateSet;
        public uint IeOffset;
        public uint IeSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WlanBssListHeader
    {
        public uint TotalSize;
        public uint NumberOfItems;
        // WlanBssEntry[NumberOfItems] follows, 8-byte aligned.
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WlanAssociationAttributes
    {
        public Dot11Ssid Ssid;
        public int BssType;
        public fixed byte Bssid[6];
        public int PhyType;
        public uint PhyIndex;
        public uint SignalQuality;
        public uint RxRate;
        public uint TxRate;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WlanSecurityAttributes
    {
        public int SecurityEnabled;
        public int OneXEnabled;
        public int AuthAlgorithm;
        public int CipherAlgorithm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WlanConnectionAttributes
    {
        public int State;
        public int ConnectionMode;
        public fixed char ProfileName[256];
        public WlanAssociationAttributes Association;
        public WlanSecurityAttributes Security;
    }

    [LibraryImport("wlanapi.dll")]
    public static partial int WlanOpenHandle(uint clientVersion, nint reserved, out uint negotiatedVersion, out nint clientHandle);

    [LibraryImport("wlanapi.dll")]
    public static partial int WlanCloseHandle(nint clientHandle, nint reserved);

    [LibraryImport("wlanapi.dll")]
    public static partial int WlanEnumInterfaces(nint clientHandle, nint reserved, out nint interfaceList);

    [LibraryImport("wlanapi.dll")]
    public static partial int WlanScan(nint clientHandle, in Guid interfaceGuid, nint ssid, nint ieData, nint reserved);

    [LibraryImport("wlanapi.dll")]
    public static partial int WlanGetNetworkBssList(nint clientHandle, in Guid interfaceGuid, nint ssid, int bssType,
        [MarshalAs(UnmanagedType.Bool)] bool securityEnabled, nint reserved, out nint bssList);

    [LibraryImport("wlanapi.dll")]
    public static partial int WlanQueryInterface(nint clientHandle, in Guid interfaceGuid, int opCode, nint reserved,
        out uint dataSize, out nint data, nint opcodeValueType);

    [LibraryImport("wlanapi.dll")]
    public static partial void WlanFreeMemory(nint memory);

    public static string ReadSsid(in Dot11Ssid ssid)
    {
        fixed (byte* p = ssid.Ssid)
        {
            var len = (int)Math.Min(ssid.Length, 32u);
            return System.Text.Encoding.UTF8.GetString(p, len);
        }
    }

    public static string ReadMac(byte* bssid) => Core.Signals.RadioMath.FormatMac(new ReadOnlySpan<byte>(bssid, 6));
}

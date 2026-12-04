using System.Globalization;
using System.IO.Compression;

namespace SignalSpotter.Core.Signals;

/// <summary>How a MAC address was assigned, from the two flag bits of its first octet.</summary>
public enum MacAddressKind
{
    /// <summary>Not a parseable 48-bit MAC.</summary>
    Invalid,
    /// <summary>Globally unique, assigned by the IEEE to a manufacturer: the vendor can be looked up.</summary>
    Universal,
    /// <summary>Locally administered (bit 0x02): private/randomised MACs and virtual BSSIDs; no vendor.</summary>
    LocallyAdministered,
    /// <summary>Group address (bit 0x01); never a device's own address.</summary>
    Multicast,
}

/// <summary>
/// Offline MAC → manufacturer lookup from the IEEE registries (MA-L 24-bit, MA-M 28-bit, MA-S
/// 36-bit). The data is an embedded resource built by <c>tools/build_oui.py</c>; it is loaded
/// on first use (~54k prefixes) and is thread-safe afterwards.
/// </summary>
public static class MacVendors
{
    private const string ResourceName = "SignalSpotter.Core.Data.oui.tsv.gz";

    private sealed record Table(
        Dictionary<uint, string> Large, Dictionary<uint, string> Medium, Dictionary<ulong, string> Small, string Source);

    private static readonly Lazy<Table> Data = new(Load, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Description line of the embedded data (registry and build date).</summary>
    public static string Source => Data.Value.Source;

    /// <summary>Number of prefixes in the embedded data.</summary>
    public static int Count => Data.Value.Large.Count + Data.Value.Medium.Count + Data.Value.Small.Count;

    /// <summary>Parses "aa:bb:cc:dd:ee:ff", "AA-BB-…" or "aabbccddeeff" into a 48-bit value.</summary>
    public static bool TryParse(string? mac, out ulong value)
    {
        value = 0;
        if (string.IsNullOrEmpty(mac)) return false;
        var digits = 0;
        foreach (var ch in mac)
        {
            if (ch is ':' or '-' or '.') continue;
            var v = ch switch
            {
                >= '0' and <= '9' => ch - '0',
                >= 'a' and <= 'f' => ch - 'a' + 10,
                >= 'A' and <= 'F' => ch - 'A' + 10,
                _ => -1,
            };
            if (v < 0 || ++digits > 12) return false;
            value = (value << 4) | (uint)v;
        }
        return digits == 12;
    }

    public static MacAddressKind Classify(string? mac)
    {
        if (!TryParse(mac, out var value)) return MacAddressKind.Invalid;
        var first = (byte)(value >> 40);
        if ((first & 0x01) != 0) return MacAddressKind.Multicast;
        if ((first & 0x02) != 0) return MacAddressKind.LocallyAdministered;
        return MacAddressKind.Universal;
    }

    /// <summary>
    /// Manufacturer of a universally administered MAC, using the most specific registry block;
    /// null for private/locally administered, multicast or unknown addresses.
    /// </summary>
    public static string? Lookup(string? mac)
    {
        if (!TryParse(mac, out var value) || ((value >> 40) & 0x03) != 0) return null;
        var t = Data.Value;
        if (t.Small.TryGetValue(value >> 12, out var s)) return s;
        if (t.Medium.TryGetValue((uint)(value >> 20), out var m)) return m;
        return t.Large.TryGetValue((uint)(value >> 24), out var l) ? l : null;
    }

    private static Table Load()
    {
        var large = new Dictionary<uint, string>(41000);
        var medium = new Dictionary<uint, string>(7000);
        var small = new Dictionary<ulong, string>(7500);
        var names = new Dictionary<string, string>(StringComparer.Ordinal); // share repeated vendor strings
        var source = "";

        using var stream = typeof(MacVendors).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing embedded resource {ResourceName}.");
        using var reader = new StreamReader(new GZipStream(stream, CompressionMode.Decompress));
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith('#')) { source = line.TrimStart('#', ' '); continue; }
            var tab = line.IndexOf('\t');
            if (tab <= 0 || !ulong.TryParse(line.AsSpan(0, tab), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var prefix))
                continue;
            var name = line[(tab + 1)..];
            if (!names.TryGetValue(name, out var shared)) names[name] = shared = name;
            switch (tab)
            {
                case 6: large[(uint)prefix] = shared; break;
                case 7: medium[(uint)prefix] = shared; break;
                case 9: small[prefix] = shared; break;
            }
        }
        return new Table(large, medium, small, source);
    }
}

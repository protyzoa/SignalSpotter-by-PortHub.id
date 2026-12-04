namespace SignalSpotter.Core.Signals;

/// <summary>
/// Names for common Bluetooth SIG company identifiers found in BLE manufacturer data.
/// Deliberately short; extend from the Bluetooth SIG "Assigned Numbers" list as needed.
/// </summary>
public static class BluetoothCompanies
{
    private static readonly Dictionary<ushort, string> Names = new()
    {
        [0x0000] = "Ericsson",
        [0x0002] = "Intel",
        [0x0006] = "Microsoft",
        [0x000F] = "Broadcom",
        [0x004C] = "Apple",
        [0x0059] = "Nordic Semiconductor",
        [0x0075] = "Samsung",
        [0x0087] = "Garmin",
        [0x00E0] = "Google",
        [0x0171] = "Amazon",
        [0x02E5] = "Espressif",
        [0x038F] = "Xiaomi",
        [0x0499] = "Ruuvi",
    };

    public static string? TryGetName(ushort? companyId) =>
        companyId is { } id && Names.TryGetValue(id, out var name) ? name : null;
}

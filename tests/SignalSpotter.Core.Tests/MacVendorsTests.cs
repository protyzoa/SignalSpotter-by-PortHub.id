using SignalSpotter.Core.Signals;

namespace SignalSpotter.Core.Tests;

public class MacVendorsTests
{
    [Theory]
    [InlineData("ac:bc:32:12:34:56", "Apple")]
    [InlineData("AC-BC-32-12-34-56", "Apple")]
    [InlineData("f4f26d000001", "TP-LINK Technologies")]
    [InlineData("d8:3a:dd:00:00:01", "Raspberry Pi Trading")]
    public void Looks_up_ma_l_vendor(string mac, string vendor) =>
        Assert.Equal(vendor, MacVendors.Lookup(mac));

    [Fact]
    public void Prefers_the_most_specific_block()
    {
        // 70:B3:D5 and 00:55:DA are subdivided: MA-S (36-bit) and MA-M (28-bit) entries win.
        Assert.Equal("SOREDI touch systems", MacVendors.Lookup("70:b3:d5:00:1f:ff"));
        Assert.Equal("Gogo BA", MacVendors.Lookup("70:b3:d5:00:2a:bc"));
        Assert.Equal("Shinko Technos", MacVendors.Lookup("00:55:da:01:23:45"));
        Assert.Equal("KoolPOS", MacVendors.Lookup("00:55:da:12:34:56"));
    }

    [Theory]
    [InlineData("ae:bc:32:12:34:56")] // Apple OUI with the locally administered bit: private MAC
    [InlineData("01:00:5e:00:00:01")] // multicast
    [InlineData("00:00:00")]
    [InlineData("zz:bc:32:12:34:56")]
    [InlineData("")]
    [InlineData(null)]
    public void Returns_null_without_a_real_vendor(string? mac) =>
        Assert.Null(MacVendors.Lookup(mac));

    [Theory]
    [InlineData("ac:bc:32:12:34:56", MacAddressKind.Universal)]
    [InlineData("02:11:22:33:44:55", MacAddressKind.LocallyAdministered)]
    [InlineData("da:a1:19:00:00:01", MacAddressKind.LocallyAdministered)]
    [InlineData("01:00:5e:00:00:01", MacAddressKind.Multicast)]
    [InlineData("bogus", MacAddressKind.Invalid)]
    public void Classifies_address(string mac, MacAddressKind kind) =>
        Assert.Equal(kind, MacVendors.Classify(mac));

    [Fact]
    public void Embedded_data_is_loaded()
    {
        Assert.True(MacVendors.Count > 50_000);
        Assert.StartsWith("IEEE", MacVendors.Source);
    }
}

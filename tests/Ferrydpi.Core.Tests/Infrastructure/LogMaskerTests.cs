using Ferrydpi.Core.Logging;

namespace Ferrydpi.Core.Tests.Infrastructure;

public class LogMaskerTests
{
    private readonly LogMasker _masker = new("enes", "DESKTOP-ABC123", @"C:\Users\enes");

    [Theory]
    [InlineData("connected to 162.159.135.232:443", "connected to ***:443")]
    [InlineData("public ip 85.105.10.20", "public ip ***")]
    [InlineData("v6 2a01:4f8:c17:abcd::1 reached", "v6 *** reached")]
    public void Masks_public_addresses(string input, string expected) =>
        Assert.Equal(expected, _masker.Apply(input));

    [Theory]
    [InlineData("listening on 127.0.0.1:1080")]
    [InlineData("gateway 192.168.1.1")]
    [InlineData("lan 10.0.0.5 and 172.20.1.1")]
    [InlineData("loopback ::1")]
    [InlineData("version 8.0.30.1234.5")]
    public void Keeps_private_and_non_addresses(string input) =>
        Assert.Equal(input, _masker.Apply(input));

    [Fact]
    public void Masks_user_and_machine_names_as_whole_words()
    {
        var result = _masker.Apply("user enes on DESKTOP-ABC123 wrote to Enes's folder; genesis stays");
        Assert.DoesNotContain("enes ", result, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DESKTOP-ABC123", result);
        Assert.Contains("genesis", result);
    }

    [Fact]
    public void Masks_any_profile_path()
    {
        var result = _masker.Apply(@"opened C:\Users\enes\AppData\Local\Discord and C:\Users\someone\x.txt");
        Assert.Equal(@"opened C:\Users\***\AppData\Local\Discord and C:\Users\***\x.txt", result);
    }

    [Fact]
    public void Short_names_are_not_used_as_patterns()
    {
        var masker = new LogMasker("a", "PC", null);
        Assert.Equal("a PC value", masker.Apply("a PC value"));
    }
}

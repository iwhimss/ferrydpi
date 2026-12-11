using System.Net;
using System.Net.Sockets;
using Ferrydpi.Core.Dns;
using Ferrydpi.Core.Probes;
using Ferrydpi.Core.Tests.Infrastructure;
using static Ferrydpi.Core.Tests.Dns.DohTests;

namespace Ferrydpi.Core.Tests.Dns;

public class DnsProtectionTests
{
    private static FakeAdapters TwoAdapters() => new()
    {
        Current =
        {
            ["{wifi}"] = ([], []), // DHCP
            ["{eth}"] = (["192.168.1.1", "8.8.4.4"], ["fd00::1"]), // static
        },
    };

    [Fact]
    public async Task Native_on_then_off_puts_every_adapter_back_exactly()
    {
        using var dir = new TempDir();
        var adapters = TwoAdapters();
        var before = adapters.Current.ToDictionary(k => k.Key, v => (string.Join(",", v.Value.V4), string.Join(",", v.Value.V6)));
        var runner = new FakeRunner();
        await using var dns = new DnsProtection(new DnsLedger(Path.Combine(dir.Path, "l.json")), adapters, new Win11NativeDoh(runner));

        var on = await dns.EnableAsync("cloudflare");
        Assert.Equal(DnsProtectionState.On, on.State);
        Assert.Equal(2, on.Adapters);
        Assert.Equal(["1.1.1.1", "9.9.9.9"], adapters.Current["{wifi}"].V4);
        Assert.Contains("9.9.9.9", runner.Registered); // fallback provider upgraded to DoH too

        var off = await dns.RestoreAsync();
        Assert.Equal(DnsProtectionState.Off, off.State);
        Assert.Equal(before, adapters.Current.ToDictionary(k => k.Key, v => (string.Join(",", v.Value.V4), string.Join(",", v.Value.V6))));
        Assert.Equal(["1.1.1.1"], runner.Registered); // only Windows' own registration is left
        Assert.False(File.Exists(Path.Combine(dir.Path, "l.json")));
    }

    [Fact]
    public async Task A_new_network_is_backed_up_covered_and_restored()
    {
        using var dir = new TempDir();
        var adapters = TwoAdapters();
        await using var dns = new DnsProtection(new DnsLedger(Path.Combine(dir.Path, "l.json")), adapters, new Win11NativeDoh(new FakeRunner()));
        await dns.EnableAsync("quad9");

        adapters.Current["{hotspot}"] = (["172.20.10.1"], []);
        await dns.RefreshAdaptersAsync();
        Assert.Equal(3, dns.Status.Adapters);
        Assert.Equal(["9.9.9.9", "1.1.1.1"], adapters.Current["{hotspot}"].V4);

        await dns.RestoreAsync();
        Assert.Equal(["172.20.10.1"], adapters.Current["{hotspot}"].V4);
    }

    [Fact]
    public async Task A_failure_half_way_undoes_what_was_already_changed()
    {
        using var dir = new TempDir();
        var adapters = TwoAdapters();
        adapters.BrokenApply = "{eth}";
        await using var dns = new DnsProtection(new DnsLedger(Path.Combine(dir.Path, "l.json")), adapters, new Win11NativeDoh(new FakeRunner()));

        var status = await dns.EnableAsync("cloudflare");
        Assert.Equal(DnsProtectionState.Failed, status.State);
        Assert.Equal(DnsProtectionError.ApplyFailed, status.Error);
        Assert.Empty(adapters.Current["{wifi}"].V4); // back to DHCP
    }

    [Fact]
    public async Task After_a_crash_the_next_start_restores_then_turns_protection_back_on()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "l.json");
        var adapters = TwoAdapters();
        var runner = new FakeRunner();
        var first = new DnsProtection(new DnsLedger(path), adapters, new Win11NativeDoh(runner));
        await first.EnableAsync("cloudflare"); // ...and the process dies without RestoreAsync

        await using var second = new DnsProtection(new DnsLedger(path), adapters, new Win11NativeDoh(runner));
        Assert.True(second.Status.PendingRestore);
        await second.StartupAsync(enabled: false, "cloudflare");
        Assert.Equal(["192.168.1.1", "8.8.4.4"], adapters.Current["{eth}"].V4);
        Assert.False(new DnsLedger(path).HasPendingChanges);

        await second.StartupAsync(enabled: true, "cloudflare");
        Assert.Equal(DnsProtectionState.On, second.Status.State);
    }

    [Fact]
    public async Task Forwarder_mode_points_adapters_at_loopback_and_reports_a_busy_port()
    {
        using var dir = new TempDir();
        var port = FreePort();
        var adapters = TwoAdapters();
        var resolver = new FakeResolver(q => Answer(q, 60));
        await using (var dns = new DnsProtection(new DnsLedger(Path.Combine(dir.Path, "l.json")), adapters, native: null, resolverFactory: _ => resolver, forwarderPort: port))
        {
            var on = await dns.EnableAsync("cloudflare");
            Assert.Equal(DnsProtectionState.On, on.State);
            Assert.Equal(DnsProtection.ForwarderMode, on.Mode);
            Assert.Equal(["127.0.0.1"], adapters.Current["{wifi}"].V4);
            await dns.RestoreAsync();
        }

        using var other = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ExclusiveAddressUse = true };
        other.Bind(new IPEndPoint(IPAddress.Loopback, port));
        await using var busy = new DnsProtection(new DnsLedger(Path.Combine(dir.Path, "l2.json")), adapters, native: null, resolverFactory: _ => resolver, forwarderPort: port);
        var status = await busy.EnableAsync("cloudflare");
        Assert.Equal(DnsProtectionError.PortInUse, status.Error);
        Assert.Empty(adapters.Current["{wifi}"].V4); // nothing was changed
    }

    [Fact]
    public void Vpn_and_virtual_adapters_are_left_alone_and_netsh_commands_keep_dhcp()
    {
        Assert.True(WindowsAdapterDns.IsVpnOrVirtual("WireGuard Tunnel", "WireGuard", System.Net.NetworkInformation.NetworkInterfaceType.Unknown));
        Assert.True(WindowsAdapterDns.IsVpnOrVirtual("vEthernet (Default Switch)", "Hyper-V Virtual Ethernet Adapter", System.Net.NetworkInformation.NetworkInterfaceType.Ethernet));
        Assert.False(WindowsAdapterDns.IsVpnOrVirtual("Wi-Fi", "Intel(R) Wi-Fi 6 AX201", System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211));

        Assert.Equal("interface ipv4 set dnsservers name=7 source=dhcp", string.Join(' ', WindowsAdapterDns.Commands("ipv4", 7, []).Single()));
        var cmds = WindowsAdapterDns.Commands("ipv4", 7, ["1.1.1.1", "9.9.9.9"]).Select(c => string.Join(' ', c)).ToList();
        Assert.Equal(2, cmds.Count);
        Assert.Contains("source=static address=1.1.1.1", cmds[0]);
        Assert.Contains("add dnsservers name=7 address=9.9.9.9 index=2", cmds[1]);
    }

    [Fact]
    public void Answer_addresses_are_read_from_replies()
    {
        var reply = Answer(Ferrydpi.Core.Dns.DnsMessage.Query(1, "discord.com"), 60, [162, 159, 135, 232]);
        Assert.Equal([IPAddress.Parse("162.159.135.232")], Ferrydpi.Core.Dns.DnsMessage.Addresses(reply));
        Assert.True(DnsProbe.IsSuspicious(IPAddress.Parse("195.175.254.2")));
    }
}

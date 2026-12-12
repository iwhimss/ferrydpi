using Ferrydpi.Core.Control;
using Ferrydpi.Core.Dns;
using Ferrydpi.Core.Probes;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Tests.Infrastructure;
using static Ferrydpi.Core.Tests.Dns.DohTests;

namespace Ferrydpi.Core.Tests.Control;

public partial class ConnectionControllerTests
{
    /// <summary>DNS probe that reports "poisoned" unless the adapter points at Cloudflare.</summary>
    private sealed class AdapterDnsProbe(FakeAdapters adapters) : IProbe
    {
        public int Runs;

        public ProbeKind Kind => ProbeKind.Dns;

        public bool AppliesTo(Profile profile) => true;

        public Task<ProbeResult> RunAsync(Profile profile, ProbeContext context, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Runs);
            return Task.FromResult(adapters.Current["{wifi}"].V4.Contains("1.1.1.1")
                ? new ProbeResult(ProbeKind.Dns, ProbeOutcome.Passed, TimeSpan.Zero, "ok")
                : new ProbeResult(ProbeKind.Dns, ProbeOutcome.Failed, TimeSpan.Zero, "poisoned"));
        }
    }

    [Fact]
    public async Task Poisoned_dns_with_protection_on_reapplies_it_and_searches_again()
    {
        using var dir = new TempDir();
        var adapters = new FakeAdapters { Current = { ["{wifi}"] = (["192.168.1.1"], []) } };
        await using var dns = new DnsProtection(new DnsLedger(dir.File("dns.json")), adapters, new Win11NativeDoh(new FakeRunner()));
        var probe = new AdapterDnsProbe(adapters);
        using var rig = Make(dir, s => s is not null, dns: dns, extraProbe: probe);
        Assert.Equal(DnsProtectionState.On, (await dns.EnableAsync("cloudflare")).State);

        // Something else (here: the service at its start) put the operator's DNS back behind our back.
        adapters.Current["{wifi}"] = (["192.168.1.1"], []);
        await rig.Controller.SearchAsync(fullScan: false);

        Assert.Contains("1.1.1.1", adapters.Current["{wifi}"].V4);
        Assert.Equal(ConnectionState.Connected, rig.Controller.Status.State);
        Assert.True(probe.Runs >= 2);
    }

    [Fact]
    public async Task Poisoned_dns_that_stays_poisoned_stops_with_the_dns_error()
    {
        using var dir = new TempDir();
        var adapters = new FakeAdapters { Current = { ["{wifi}"] = (["192.168.1.1"], []) } };
        // Applying writes Cloudflare, but the network keeps answering wrong: the probe never sees 1.1.1.1.
        await using var dns = new DnsProtection(new DnsLedger(dir.File("dns.json")), adapters, new Win11NativeDoh(new FakeRunner()));
        var stuck = new FakeAdapters { Current = { ["{wifi}"] = (["192.168.1.1"], []) } };
        using var rig = Make(dir, s => s is not null, dns: dns, extraProbe: new AdapterDnsProbe(stuck));
        await dns.EnableAsync("cloudflare");

        await rig.Controller.SearchAsync(fullScan: false);

        Assert.Equal(ConnectionState.Error, rig.Controller.Status.State);
        Assert.Equal(ConnectionProblem.DnsPoisoned, rig.Controller.Status.Problem);
        Assert.Empty(rig.Zapret.Started); // No candidate was tried on a poisoned DNS.
    }
}

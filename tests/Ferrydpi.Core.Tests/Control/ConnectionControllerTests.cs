using Ferrydpi.Core.Control;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Finder;
using Ferrydpi.Core.Network;
using Ferrydpi.Core.Probes;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Strategies;
using Ferrydpi.Core.Tests.Finder;
using Ferrydpi.Core.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Tests.Control;

public partial class ConnectionControllerTests
{
    internal sealed record Rig(ConnectionController Controller, FakeEngine Zapret, FakeEngine ByeDpi, SettingsStore Settings, AsnResolver Asn) : IDisposable
    {
        public void Dispose() => Asn.Dispose();
    }

    internal static Rig Make(TempDir dir, Func<string?, bool> passes, string? settingsJson = null, Func<bool>? removeDriver = null, UserStrategyStore? userStrategies = null,
        Ferrydpi.Core.Dns.DnsProtection? dns = null, IProbe? extraProbe = null)
    {
        if (settingsJson is not null) File.WriteAllText(dir.File("settings.json"), settingsJson);
        var settings = new SettingsStore(dir.File("settings.json"));
        var zapret = new FakeEngine();
        var byedpi = new FakeEngine("byedpi");
        var memory = new StrategyMemory(dir.File("mem.json"));
        var probes = new IProbe[]
        {
            new FakeProbe(ProbeKind.Tls, passes, zapret, other: byedpi),
            new FakeProbe(ProbeKind.Gateway, passes, zapret, other: byedpi),
        };
        if (extraProbe is not null) probes = [.. probes, extraProbe];
        var finder = new StrategyFinder([zapret, byedpi], new StrategyCatalog(), probes, memory);
        // First run is not completed, so the resolver never makes a request.
        var asn = new AsnResolver(new HttpClient(), settings, new OperatorCatalog(), dir.File("asn.json"), watchNetwork: false);
        var controller = new ConnectionController([zapret, byedpi], finder, new StrategyCatalog(), new ProfileStore(), settings, memory, asn,
            NullLogger<ConnectionController>.Instance, dns: dns, removeDriver: removeDriver, userStrategies: userStrategies);
        return new Rig(controller, zapret, byedpi, settings, asn);
    }

    [Fact]
    public void Settings_from_v01_keep_their_saved_zapret_strategy()
    {
        using var dir = new TempDir();
        var tcp = new StrategyCatalog().For("zapret", StrategyProtocol.TcpTls)[0].Id;
        // v0.1 wrote no engine mode; the selection already carried "engine".
        var json = """{"schemaVersion":1,"selectedStrategies":{"discord":{"engine":"zapret","strategyIds":["TCP"]}}}""".Replace("TCP", tcp);
        using var rig = Make(dir, _ => true, json);

        Assert.Equal(EngineMode.Auto, rig.Settings.Current.EngineMode);
        Assert.Equal(tcp, rig.Controller.Saved(rig.Controller.Primary)!.Tcp!.Id);

        rig.Controller.SetMode(EngineMode.SafeOnly);
        Assert.Null(rig.Controller.Saved(rig.Controller.Primary)); // zapret strategy is not used in safe mode
    }

    [Fact]
    public async Task Safe_only_search_connects_through_byedpi()
    {
        using var dir = new TempDir();
        using var rig = Make(dir, s => s?.StartsWith("bd-") == true);
        rig.Controller.SetMode(EngineMode.SafeOnly);

        await rig.Controller.SearchAsync(fullScan: false);

        Assert.Empty(rig.Zapret.Started);
        Assert.Equal(ConnectionState.Connected, rig.Controller.Status.State);
        Assert.True(rig.Controller.Status.IsSafeMode);
        Assert.Equal("byedpi", rig.Settings.Current.SelectedStrategies["discord"].Engine);
        Assert.Equal(EngineState.Running, rig.ByeDpi.State);
    }

    [Fact]
    public async Task Driver_failure_falls_back_and_remembers_the_engine()
    {
        using var dir = new TempDir();
        using var rig = Make(dir, s => s?.StartsWith("bd-") == true);
        rig.Zapret.FailWith = EngineErrorKind.DriverLoadFailed;

        await rig.Controller.SearchAsync(fullScan: false);

        Assert.True(rig.Controller.Status.IsSafeMode);
        Assert.Equal(EngineErrorKind.DriverLoadFailed, rig.Controller.Status.FellBackFrom!.Kind);

        // A later Start uses the saved ByeDPI strategy without touching zapret.
        await rig.Controller.StopAsync();
        rig.Zapret.FailWith = null;
        var before = rig.Zapret.Started.Count;
        await rig.Controller.StartAsync();
        Assert.Equal(before, rig.Zapret.Started.Count);
        Assert.Equal(EngineState.Running, rig.ByeDpi.State);
    }
}

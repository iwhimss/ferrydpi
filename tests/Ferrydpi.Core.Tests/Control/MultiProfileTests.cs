using Ferrydpi.Core.Control;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Engines.Zapret;
using Ferrydpi.Core.Finder;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Strategies;
using Ferrydpi.Core.Tests.Infrastructure;

namespace Ferrydpi.Core.Tests.Control;

public class MultiProfileTests
{
    private static readonly ProfileStore Store = new();
    private static readonly StrategyCatalog Catalog = new();

    private static Strategy Tcp(int i) => Catalog.For("zapret", StrategyProtocol.TcpTls)[i];

    [Fact]
    public void Roblox_profile_is_built_in_and_needs_zapret()
    {
        var roblox = Store.Get("roblox");
        Assert.True(roblox.Options.RequiresZapret);
        Assert.Null(roblox.Traffic.Voice);
        Assert.Contains("roblox.com", roblox.Hosts);
        Assert.Empty(ProfileStore.Conflicts([Store.Get("discord"), roblox]));
    }

    [Fact]
    public void Each_profile_gets_its_own_section_in_order()
    {
        var request = new EngineRequest([
            new ProfileRun(Store.Get("discord"), new StrategySet(Tcp(0), null, null)),
            new ProfileRun(Store.Get("roblox"), new StrategySet(Tcp(1), null, null)),
        ]);
        var args = WinwsArgumentBuilder.Build(request, p => new ProfileFiles($"C:/h/{p.Id}.txt", null));

        var discord = args.ToList().IndexOf("--hostlist=C:/h/discord.txt");
        var roblox = args.ToList().IndexOf("--hostlist=C:/h/roblox.txt");
        Assert.True(discord > 0 && roblox > discord);
        Assert.Contains("--new", args.Skip(discord).Take(roblox - discord));
        Assert.Equal(Tcp(1).Args[0], args[roblox + 1]);
    }

    [Fact]
    public void Overlapping_hosts_are_reported_for_the_later_profile()
    {
        var a = new Profile { Id = "a", Hosts = ["example.com"] };
        var b = new Profile { Id = "b", Hosts = ["www.example.com", "other.org"] };

        var c = Assert.Single(ProfileStore.Conflicts([a, b]));
        Assert.Equal(new HostConflict("www.example.com", "a", "b"), c);
        Assert.DoesNotContain(ProfileStore.Conflicts([b, a]), x => x.Host == "other.org");
    }

    private static string Settings(params string[] enabled) =>
        "{\"schemaVersion\":1,\"enabledProfiles\":[" + string.Join(",", enabled.Select(e => $"\"{e}\"")) + "],\"selectedStrategies\":{\"discord\":{\"engine\":\"zapret\",\"strategyIds\":[\"" + Tcp(0).Id + "\"]}}}";

    [Fact]
    public async Task Searching_roblox_keeps_discord_running_next_to_it()
    {
        using var dir = new TempDir();
        var winner = Tcp(2).Id;
        using var rig = ConnectionControllerTests.Make(dir, s => s == winner, Settings("discord", "roblox"));

        var result = await rig.Controller.SearchProfileAsync("roblox", fullScan: false);

        Assert.Equal(FinderOutcome.Found, result!.Outcome);
        Assert.Equal("zapret", rig.Settings.Current.SelectedStrategies["roblox"].Engine);
        var running = rig.Zapret.CurrentRequest!.Profiles;
        Assert.Equal(["discord", "roblox"], running.Select(r => r.Profile.Id));
        Assert.Equal(Tcp(0).Id, running[0].Strategies.Tcp!.Id);
        Assert.Equal(winner, running[1].Strategies.Tcp!.Id);
        Assert.Equal(["discord", "roblox"], rig.Controller.Status.ActiveProfiles);
        Assert.Empty(rig.ByeDpi.Started); // roblox never tries the proxy engine
    }

    [Fact]
    public async Task Turning_a_profile_off_restarts_without_it()
    {
        using var dir = new TempDir();
        var winner = Tcp(2).Id;
        using var rig = ConnectionControllerTests.Make(dir, s => s == winner, Settings("discord", "roblox"));
        await rig.Controller.SearchProfileAsync("roblox", fullScan: false);

        rig.Settings.Update(s => s.EnabledProfiles = ["discord"]);
        await rig.Controller.ApplyProfilesAsync();
        Assert.Equal(["discord"], rig.Zapret.CurrentRequest!.Profiles.Select(r => r.Profile.Id));

        rig.Settings.Update(s => s.EnabledProfiles = []);
        await rig.Controller.ApplyProfilesAsync();
        Assert.Equal(ConnectionState.Stopped, rig.Controller.Status.State);
    }

    [Fact]
    public async Task Safe_mode_does_not_search_roblox()
    {
        using var dir = new TempDir();
        using var rig = ConnectionControllerTests.Make(dir, _ => true, Settings("discord", "roblox"));
        rig.Controller.SetMode(EngineMode.SafeOnly);

        Assert.Null(await rig.Controller.SearchProfileAsync("roblox", fullScan: false));
        Assert.Empty(rig.Zapret.Started);
    }

    [Fact]
    public async Task Search_all_tries_what_worked_for_discord_first()
    {
        using var dir = new TempDir();
        var shared = Tcp(3).Id;
        using var rig = ConnectionControllerTests.Make(dir, s => s == shared, Settings("discord", "roblox"));
        rig.Settings.Update(s => s.SelectedStrategies.Clear());

        await rig.Controller.SearchAllAsync(fullScan: false);

        Assert.Equal(shared, rig.Settings.Current.SelectedStrategies["roblox"].StrategyIds[0]);
        var robloxTries = rig.Zapret.Started.SkipWhile(s => s != shared).Skip(1).ToList();
        Assert.Equal(shared, robloxTries.First()); // second search starts with the shared winner
    }
}

public class StrategyMemoryProfileTests
{
    [Fact]
    public void Old_memory_files_become_discord_entries()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("mem.json"), """{"AS1":[{"strategyId":"s1","lastPassed":true,"successes":2}]}""");

        var memory = new StrategyMemory(dir.File("mem.json"));

        Assert.Equal(2, memory.Get("AS1", "s1", "discord")!.Successes);
        Assert.Null(memory.Get("AS1", "s1", "roblox"));
        memory.Record("AS1", "s1", passed: false, profile: "roblox");
        Assert.Equal(1, new StrategyMemory(dir.File("mem.json")).Get("AS1", "s1", "roblox")!.Failures);
        Assert.Contains("AS1|discord", File.ReadAllText(dir.File("mem.json")));
    }

    [Fact]
    public void Strategies_can_be_limited_to_profiles()
    {
        var catalog = new StrategyCatalog();
        var list = catalog.Parse("""
            {"schemaVersion":1,"listVersion":9,"strategies":[
              {"id":"r1","engine":"zapret","protocol":"tcpTls","args":["--dpi-desync=fake"],"cost":1,"profiles":["roblox"]},
              {"id":"bad","engine":"zapret","protocol":"tcpTls","args":["--dpi-desync=fake"],"cost":1,"profiles":["Not Valid"]}]}
            """, out _);

        var r1 = Assert.Single(list);
        Assert.True(r1.AppliesTo("roblox"));
        Assert.False(r1.AppliesTo("discord"));
    }
}

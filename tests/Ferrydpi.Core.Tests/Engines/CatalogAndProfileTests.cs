using Ferrydpi.Core.Platform;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Strategies;
using Ferrydpi.Core.Tests.Infrastructure;

namespace Ferrydpi.Core.Tests.Engines;

public class CatalogAndProfileTests
{
    [Fact]
    public void Built_in_list_loads_with_all_protocols()
    {
        var catalog = new StrategyCatalog();
        Assert.InRange(catalog.All.Count, 25, 40);
        Assert.NotEmpty(catalog.For("byedpi", StrategyProtocol.TcpTls));
        Assert.NotEmpty(catalog.For("zapret", StrategyProtocol.TcpTls));
        Assert.NotEmpty(catalog.For("zapret", StrategyProtocol.UdpQuic));
        Assert.NotEmpty(catalog.For("zapret", StrategyProtocol.UdpVoice));
    }

    [Fact]
    public void Candidates_are_sorted_by_cost()
    {
        var costs = new StrategyCatalog().For("zapret", StrategyProtocol.TcpTls).Select(s => s.Cost).ToList();
        Assert.Equal(costs.Order(), costs);
    }

    [Fact]
    public void Broken_entries_are_skipped()
    {
        const string json = """
        { "schemaVersion": 1, "listVersion": 7, "strategies": [
          { "id": "ok", "engine": "zapret", "protocol": "tcpTls", "args": ["--dpi-desync=fake"], "cost": 1 },
          { "id": "bad-arg", "engine": "zapret", "protocol": "tcpTls", "args": ["--hostlist=x"], "cost": 1 },
          { "id": "bad-proto", "engine": "zapret", "protocol": "nope", "args": ["--dpi-desync=fake"] },
          { "engine": "zapret", "protocol": "tcpTls", "args": ["--dpi-desync=fake"] },
          { "id": "ok", "engine": "zapret", "protocol": "tcpTls", "args": ["--dpi-desync=fake"] },
          { "id": "future", "engine": "zapret", "protocol": "tcpTls", "args": ["--dpi-desync=fake"], "minAppVersion": "99.0.0" }
        ] }
        """;
        var catalog = new StrategyCatalog(appVersion: new Version(0, 1, 0));
        var list = catalog.Parse(json, out var version);
        Assert.Equal(7, version);
        Assert.Equal("ok", Assert.Single(list).Id);
    }

    [Fact]
    public void Discord_profile_covers_core_domains_and_voice()
    {
        var discord = new ProfileStore().Get("discord");
        Assert.Contains("discord.com", discord.Hosts);
        Assert.Contains("discord.media", discord.Hosts);
        Assert.NotNull(discord.Traffic.Voice);
        Assert.True(discord.Tests.HasVoice);
    }

    [Fact]
    public void Hostlist_is_normalized_and_not_rewritten_when_unchanged()
    {
        using var dir = new TempDir();
        var writer = new HostlistWriter(dir.Path);
        var profile = new Profile { Id = "x", Hosts = { "B.com", "a.com", " a.com ", "# comment" } };

        var path = writer.Write(profile).Hostlist!;
        Assert.Equal("a.com\nb.com\n", File.ReadAllText(path));
        var stamp = File.GetLastWriteTimeUtc(path);
        Thread.Sleep(20);
        writer.Write(profile);
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(path));
    }

    [Fact]
    public void Conflicts_ignore_our_own_processes()
    {
        var detector = new ConflictDetector(() => [("winws", 10), ("winws", 11), ("GoodbyeDPI", 12), ("warp-svc", 13), ("explorer", 14)]);
        var conflicts = detector.Detect(new HashSet<int> { 10 });

        Assert.Equal(3, conflicts.Count);
        Assert.Equal(2, conflicts.Count(c => c.Blocks));
        Assert.DoesNotContain(conflicts, c => c.ProcessId == 10);
    }
}

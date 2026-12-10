using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Engines.Zapret;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Strategies;

namespace Ferrydpi.Core.Tests.Engines;

public class WinwsArgumentBuilderTests
{
    private static readonly Profile Discord = new ProfileStore().Get("discord");
    private static readonly StrategyCatalog Catalog = new();

    private static Strategy S(StrategyProtocol p, params string[] args) => new() { Id = "t", Protocol = p, Args = args.ToList() };

    [Theory]
    [InlineData(@"C:\Program Files\Ferrydpi\data\state\hostlists\discord.txt")]
    [InlineData(@"D:\Kullanıcılar\Şükrü Öğün\Ferrydpi\data\discord.txt")]
    public void Paths_with_spaces_and_turkish_characters_stay_one_argument(string path)
    {
        var request = new EngineRequest([new ProfileRun(Discord, new StrategySet(S(StrategyProtocol.TcpTls, "--dpi-desync=multisplit"), null, null))]);

        var args = WinwsArgumentBuilder.Build(request, _ => new ProfileFiles(path, null));

        Assert.Equal(["--wf-tcp=443,80", "--filter-tcp=80,443", $"--hostlist={path}", "--dpi-desync=multisplit"], args);
    }

    [Fact]
    public void Full_set_produces_three_sections_and_merged_filters()
    {
        var set = new StrategySet(
            Catalog.For("zapret", StrategyProtocol.TcpTls)[0],
            Catalog.For("zapret", StrategyProtocol.UdpQuic)[0],
            Catalog.For("zapret", StrategyProtocol.UdpVoice)[0]);
        var args = WinwsArgumentBuilder.Build(new EngineRequest([new ProfileRun(Discord, set)]), _ => new ProfileFiles("h.txt", null));

        Assert.Equal(2, args.Count(a => a == "--new"));
        Assert.Contains("--wf-udp=19294-19344,443,50000-50100", args);
        Assert.Contains("--filter-l7=discord,stun", args);
    }

    [Theory]
    [InlineData("--hostlist=C:\\evil.txt")]
    [InlineData("--wf-tcp=1-65535")]
    [InlineData("--new")]
    [InlineData("--dpi-desync=fake --debug")]
    [InlineData("--dpi-desync=\"x\"")]
    [InlineData("calc.exe")]
    public void Unsafe_strategy_arguments_are_rejected(string arg) =>
        Assert.Throws<StrategyValidationException>(() => WinwsArgumentBuilder.Validated(S(StrategyProtocol.TcpTls, arg), StrategyProtocol.TcpTls));

    [Fact]
    public void Every_catalog_strategy_builds_for_discord()
    {
        foreach (var s in Catalog.All.Where(s => s.Engine == ZapretEngine.EngineId))
        {
            var set = s.Protocol switch
            {
                StrategyProtocol.TcpTls => new StrategySet(s, null, null),
                StrategyProtocol.UdpQuic => new StrategySet(null, s, null),
                _ => new StrategySet(null, null, s),
            };
            var args = WinwsArgumentBuilder.Build(new EngineRequest([new ProfileRun(Discord, set)]), _ => new ProfileFiles("h.txt", null));
            Assert.NotEmpty(args);
        }
    }

    [Fact]
    public void Wrong_protocol_is_rejected() =>
        Assert.Throws<StrategyValidationException>(() =>
            WinwsArgumentBuilder.Build(
                new EngineRequest([new ProfileRun(Discord, new StrategySet(S(StrategyProtocol.UdpQuic, "--dpi-desync=fake"), null, null))]),
                _ => new ProfileFiles("h.txt", null)));
}

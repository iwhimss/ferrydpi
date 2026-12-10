using System.Diagnostics;
using System.Net;
using Ferrydpi.Core.Apps;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Engines.ByeDpi;
using Ferrydpi.Core.Engines.Zapret;
using Ferrydpi.Core.Platform;
using Ferrydpi.Core.Probes;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Strategies;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Tests.Engines;

public class ByeDpiTests
{
    private static readonly Profile Discord = new ProfileStore().Get("discord");
    private static readonly IPEndPoint Loopback = new(IPAddress.Loopback, 1080);

    private static Strategy S(params string[] args) => new() { Id = "bd", Engine = "byedpi", Protocol = StrategyProtocol.TcpTls, Args = args.ToList() };

    private static EngineRequest Request(Strategy s) => new([new ProfileRun(Discord, new StrategySet(s, null, null))]);

    [Fact]
    public void Listen_address_comes_first_and_strategy_follows()
    {
        var args = ByeDpiArgumentBuilder.Build(Request(S("--split", "1+s", "--disorder", "3+s")), Loopback);

        Assert.Equal(["--ip", "127.0.0.1", "--port", "1080", "--split", "1+s", "--disorder", "3+s"], args);
    }

    [Theory]
    [InlineData("--ip", "0.0.0.0")]
    [InlineData("--port", "80")]
    [InlineData("--hosts", "C:\\list.txt")]
    [InlineData("--fake-data", "C:\\payload.bin")]
    [InlineData("--debug", "2")]
    [InlineData("--split", "1 --ip 0.0.0.0")]
    [InlineData("--split", "--ip")]
    public void Reserved_options_and_unsafe_values_are_rejected(string option, string value)
    {
        Assert.Throws<StrategyValidationException>(() => ByeDpiArgumentBuilder.Validated(S(option, value)));
    }

    [Fact]
    public void Odd_argument_count_is_rejected()
    {
        Assert.Throws<StrategyValidationException>(() => ByeDpiArgumentBuilder.Validated(S("--split")));
    }

    [Fact]
    public void Non_loopback_listen_address_is_refused()
    {
        Assert.Throws<ArgumentException>(() => ByeDpiArgumentBuilder.Build(Request(S("--split", "1")), new IPEndPoint(IPAddress.Any, 1080)));
    }

    [Fact]
    public void Built_in_list_has_valid_byedpi_strategies()
    {
        var list = new StrategyCatalog(appVersion: new Version(0, 2, 0)).For(ByeDpiEngine.EngineId, StrategyProtocol.TcpTls);

        Assert.True(list.Count >= 5);
        Assert.All(list, s => ByeDpiArgumentBuilder.Validated(s));
        Assert.Equal(list.OrderBy(s => s.Cost).Select(s => s.Id), list.Select(s => s.Id));
    }

    [Fact]
    public void Port_choice_prefers_previous_then_1080_then_fallback_range()
    {
        var busy = new HashSet<int> { 1080 };
        var engine = new ByeDpiEngine(new EngineIntegrity("."), new NoFactory(), NullLogger<ByeDpiEngine>.Instance, portFree: p => !busy.Contains(p));

        Assert.Equal(1090, engine.ChoosePort(1090));
        Assert.Equal(10800, engine.ChoosePort(null));
        busy.Clear();
        Assert.Equal(1080, engine.ChoosePort(null));
    }

    [Fact]
    public void Discord_installs_are_found_per_channel()
    {
        var root = @"C:\Users\u\AppData\Local";
        var launcher = new DiscordLauncher(localAppData: root, fileExists: p => p.EndsWith(@"\Discord\Update.exe") || p.EndsWith(@"\DiscordCanary\Update.exe"));

        var installs = launcher.FindInstalls();

        Assert.Equal(["Stable", "Canary"], installs.Select(i => i.Channel));
        Assert.Equal(@"C:\Users\u\AppData\Local\Discord\Update.exe", installs[0].UpdateExe);
    }

    [Fact]
    public void Discord_starts_with_proxy_flag_as_separate_arguments()
    {
        var install = new DiscordInstall("Stable", @"C:\Users\Şükrü Öğün\AppData\Local\Discord", "Discord");

        var psi = DiscordLauncher.StartInfo(install, new IPEndPoint(IPAddress.Loopback, 10801));

        Assert.Equal(["--processStart", "Discord.exe", "--process-start-args", "--proxy-server=socks5://127.0.0.1:10801"], psi.ArgumentList);
        Assert.Throws<ArgumentException>(() => DiscordLauncher.StartInfo(install, new IPEndPoint(IPAddress.Parse("10.0.0.1"), 1080)));
    }

    [Fact]
    public void Closing_discord_stops_only_that_channel()
    {
        var stopped = new List<int>();
        var processes = new[] { new RunningProcess(1, "Discord", null), new RunningProcess(2, "Discord", null), new RunningProcess(3, "DiscordPTB", null) };
        var launcher = new DiscordLauncher(processes: () => processes, stop: pid => { stopped.Add(pid); return true; });

        Assert.True(launcher.CloseRunning(new DiscordInstall("Stable", "x", "Discord")));
        Assert.Equal([1, 2], stopped);
    }

    /// <summary>
    /// Real ciadpi + a real TLS handshake with discord.com through it. Needs the engine in
    /// artifacts/engines and network access, so it only runs with FERRYDPI_LIVE=1.
    /// </summary>
    [Fact]
    public async Task Live_proxy_carries_tls_https_and_gateway()
    {
        if (Environment.GetEnvironmentVariable("FERRYDPI_LIVE") != "1") return;

        var engines = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "artifacts", "engines"));
        using var factory = new EngineProcessFactory();
        await using var engine = new ByeDpiEngine(new EngineIntegrity(engines), factory, NullLogger<ByeDpiEngine>.Instance);
        var strategy = new StrategyCatalog(appVersion: new Version(0, 2, 0)).For(ByeDpiEngine.EngineId, StrategyProtocol.TcpTls)[0];

        Assert.True(await engine.StartAsync(Request(strategy)), engine.LastError.Detail);
        var context = new ProbeContext { Socks5 = engine.Endpoint, Timeout = TimeSpan.FromSeconds(10) };
        IProbe[] probes = [new TlsProbe(), new HttpsProbe(), new GatewayProbe()];
        var results = await Task.WhenAll(probes.Select(p => p.RunAsync(Discord, context, CancellationToken.None)));
        await engine.StopAsync();

        Assert.All(results, r => Assert.True(r.Passed, r.ToString()));
    }

    private sealed class NoFactory : IEngineProcessFactory
    {
        public IEngineProcess Start(string fileName, IReadOnlyList<string> arguments, string workingDirectory) => throw new UnreachableException();
    }
}

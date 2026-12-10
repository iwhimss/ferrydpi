using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Finder;
using Ferrydpi.Core.Probes;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Strategies;
using Ferrydpi.Core.Tests.Infrastructure;

namespace Ferrydpi.Core.Tests.Finder;

/// <summary>Engine double: records what runs; the active strategy decides which probes pass.</summary>
internal sealed class FakeEngine : IEngine
{
    public List<string> Started { get; } = new();

    public EngineErrorKind? FailWith { get; set; }

    public string? ActiveTcp { get; private set; }

    public string Id => "zapret";

    public EngineState State { get; private set; }

    public EngineError LastError { get; private set; } = EngineError.None;

    public EngineRequest? CurrentRequest { get; private set; }

    public event EventHandler<EngineStateChangedEventArgs>? StateChanged;

    public Task<bool> StartAsync(EngineRequest request, CancellationToken cancellationToken = default)
    {
        if (FailWith is { } kind)
        {
            LastError = new EngineError(kind, "x");
            State = EngineState.Faulted;
            return Task.FromResult(false);
        }

        CurrentRequest = request;
        ActiveTcp = request.Profiles[0].Strategies.Tcp?.Id;
        Started.Add(ActiveTcp ?? "-");
        State = EngineState.Running;
        StateChanged?.Invoke(this, new EngineStateChangedEventArgs(State, EngineError.None));
        return Task.FromResult(true);
    }

    public Task StopAsync()
    {
        ActiveTcp = null;
        State = EngineState.Stopped;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

internal sealed class FakeProbe(ProbeKind kind, Func<string?, bool> passes, FakeEngine engine, Func<Task>? delay = null) : IProbe
{
    public ProbeKind Kind => kind;

    public bool AppliesTo(Profile profile) => true;

    public async Task<ProbeResult> RunAsync(Profile profile, ProbeContext context, CancellationToken cancellationToken)
    {
        if (delay is not null) await delay();
        cancellationToken.ThrowIfCancellationRequested();
        return new ProbeResult(kind, passes(engine.ActiveTcp) ? ProbeOutcome.Passed : ProbeOutcome.Failed, TimeSpan.Zero, "fake");
    }
}

public class StrategyFinderTests
{
    private static readonly Profile Discord = new ProfileStore().Get("discord");
    private static readonly StrategyCatalog Catalog = new();
    private static readonly IReadOnlyList<Strategy> Tcp = Catalog.For("zapret", StrategyProtocol.TcpTls);

    private static FinderOptions Fast(string? asn = "AS1", bool full = false) =>
        new() { Asn = asn, Warmup = TimeSpan.Zero, FullScan = full };

    private static (StrategyFinder, FakeEngine, StrategyMemory) Make(TempDir dir, Func<string?, bool> tls, Func<string?, bool> gateway, Func<Task>? delay = null)
    {
        var engine = new FakeEngine();
        var memory = new StrategyMemory(dir.File("mem.json"));
        var probes = new IProbe[]
        {
            new FakeProbe(ProbeKind.Tls, tls, engine, delay),
            new FakeProbe(ProbeKind.Gateway, gateway, engine),
            new FakeProbe(ProbeKind.Dns, _ => true, engine),
        };
        return (new StrategyFinder(engine, Catalog, probes, memory), engine, memory);
    }

    [Fact]
    public async Task Picks_first_passing_candidate_and_stops_early()
    {
        using var dir = new TempDir();
        var target = Tcp[3].Id;
        var (finder, engine, _) = Make(dir, s => s == target, s => s == target);

        var result = await finder.FindAsync(Discord, Fast());

        Assert.Equal(FinderOutcome.Found, result.Outcome);
        Assert.Equal(target, result.Strategies.Tcp!.Id);
        Assert.Equal(4, engine.Started.Count);
        Assert.NotNull(result.Strategies.Voice);
        Assert.Equal(EngineState.Stopped, engine.State);
    }

    [Fact]
    public async Task No_block_when_baseline_passes()
    {
        using var dir = new TempDir();
        var (finder, engine, _) = Make(dir, _ => true, _ => true);

        var result = await finder.FindAsync(Discord, Fast());

        Assert.Equal(FinderOutcome.NoBlock, result.Outcome);
        Assert.Empty(engine.Started);
    }

    [Fact]
    public async Task Partial_result_when_nothing_passes_everything()
    {
        using var dir = new TempDir();
        var webOnly = Tcp[2].Id;
        var (finder, _, _) = Make(dir, s => s == webOnly, _ => false);

        var result = await finder.FindAsync(Discord, Fast());

        Assert.Equal(FinderOutcome.Partial, result.Outcome);
        Assert.Equal(webOnly, result.Strategies.Tcp!.Id);
        Assert.Equal(Tcp.Count, result.Tried.Count);
    }

    [Fact]
    public async Task Memory_moves_previous_winner_first()
    {
        using var dir = new TempDir();
        var winner = Tcp[^1].Id;
        var (finder, engine, memory) = Make(dir, s => s == winner, s => s == winner);
        memory.Record("AS1", winner, passed: true);

        await finder.FindAsync(Discord, Fast());

        Assert.Equal([winner], engine.Started);
    }

    [Fact]
    public async Task Memory_is_per_asn_and_persists()
    {
        using var dir = new TempDir();
        var memory = new StrategyMemory(dir.File("mem.json"));
        memory.Record("AS1", "a", true);
        memory.RecordUserConfirmation("AS1", "v", false);

        var reloaded = new StrategyMemory(dir.File("mem.json"));
        Assert.Equal(1, reloaded.Get("AS1", "a")!.Successes);
        Assert.False(reloaded.Get("AS1", "v")!.UserConfirmed);
        Assert.Null(reloaded.Get("AS2", "a"));
    }

    [Fact]
    public async Task Fatal_engine_error_stops_the_search()
    {
        using var dir = new TempDir();
        var (finder, engine, _) = Make(dir, _ => false, _ => false);
        engine.FailWith = EngineErrorKind.ConflictDetected;

        var result = await finder.FindAsync(Discord, Fast());

        Assert.Equal(FinderOutcome.EngineFailed, result.Outcome);
        Assert.Equal(EngineErrorKind.ConflictDetected, result.EngineError!.Kind);
    }

    [Fact]
    public async Task Cancel_stops_engine()
    {
        using var dir = new TempDir();
        using var cts = new CancellationTokenSource();
        var calls = 0;
        var (finder, engine, _) = Make(dir, _ => false, _ => false, () =>
        {
            if (++calls == 3) cts.Cancel();
            return Task.CompletedTask;
        });

        var result = await finder.FindAsync(Discord, Fast(), cancellationToken: cts.Token);

        Assert.Equal(FinderOutcome.Cancelled, result.Outcome);
        Assert.Equal(EngineState.Stopped, engine.State);
    }

    [Fact]
    public void Rejected_voice_strategy_is_skipped()
    {
        using var dir = new TempDir();
        var (finder, _, memory) = Make(dir, _ => false, _ => false);
        var first = finder.ChooseVoice(Discord, Fast())!;
        memory.RecordUserConfirmation("AS1", first.Id, false);

        var next = finder.ChooseVoice(Discord, Fast(), skip: first.Id)!;

        Assert.NotEqual(first.Id, next.Id);
        Assert.NotEqual(first.Id, finder.ChooseVoice(Discord, Fast())!.Id);
    }

    [Fact]
    public void Dns_flags_private_and_known_block_answers()
    {
        Assert.True(DnsProbe.IsSuspicious(System.Net.IPAddress.Parse("195.175.254.2")));
        Assert.True(DnsProbe.IsSuspicious(System.Net.IPAddress.Parse("10.1.2.3")));
        Assert.False(DnsProbe.IsSuspicious(System.Net.IPAddress.Parse("162.159.137.232")));
    }
}

using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Strategies;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Tests.Engines;

internal sealed class FakeProcess : IEngineProcess
{
    private readonly TaskCompletionSource _exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static int _nextId = 1000;

    public int Id { get; } = Interlocked.Increment(ref _nextId);

    public bool HasExited => _exit.Task.IsCompleted;

    public int ExitCode { get; private set; }

    public bool Killed { get; private set; }

    public event EventHandler? Exited;

    public event EventHandler<string>? OutputLine;

    public void Emit(string line) => OutputLine?.Invoke(this, line);

    public void Exit(int code)
    {
        ExitCode = code;
        _exit.TrySetResult();
        Exited?.Invoke(this, EventArgs.Empty);
    }

    public void Kill()
    {
        Killed = true;
        ExitCode = 1;
        _exit.TrySetResult();
    }

    public Task WaitForExitAsync(CancellationToken cancellationToken) => _exit.Task.WaitAsync(cancellationToken);

    public void Dispose()
    {
    }
}

internal sealed class FakeFactory : IEngineProcessFactory
{
    public List<FakeProcess> Started { get; } = new();

    public Action<FakeProcess>? OnStart { get; set; }

    public IEngineProcess Start(string fileName, IReadOnlyList<string> arguments, string workingDirectory)
    {
        var p = new FakeProcess();
        Started.Add(p);
        OnStart?.Invoke(p);
        return p;
    }
}

internal sealed class TestEngine(FakeFactory factory, EngineError? refuse = null)
    : ProcessEngine(factory, NullLogger.Instance, new EngineOptions { StartupGrace = TimeSpan.FromMilliseconds(100), StopTimeout = TimeSpan.FromMilliseconds(200) })
{
    public override string Id => "test";

    protected override Task<EngineLaunch> PrepareAsync(EngineRequest request, CancellationToken cancellationToken) =>
        refuse is null ? Task.FromResult(new EngineLaunch("x.exe", [], ".")) : throw new EnginePreparationException(refuse);
}

public class ProcessEngineTests
{
    private static readonly EngineRequest Request = new([new ProfileRun(new Profile { Id = "p" }, new StrategySet(null, null, null))]);

    [Fact]
    public async Task Start_then_stop()
    {
        var factory = new FakeFactory();
        var engine = new TestEngine(factory);
        var states = new List<EngineState>();
        engine.StateChanged += (_, e) => states.Add(e.State);

        Assert.True(await engine.StartAsync(Request));
        await engine.StopAsync();

        Assert.True(factory.Started[0].Killed);
        Assert.Equal([EngineState.Starting, EngineState.Running, EngineState.Stopping, EngineState.Stopped], states);
    }

    [Fact]
    public async Task Early_exit_is_classified()
    {
        var factory = new FakeFactory
        {
            OnStart = p => Task.Run(async () =>
            {
                await Task.Delay(10);
                p.Emit("windivert: error opening filter: 5");
                p.Exit(1);
            }),
        };
        var engine = new TestEngine(factory);

        Assert.False(await engine.StartAsync(Request));
        Assert.Equal(EngineState.Faulted, engine.State);
        Assert.Equal(EngineErrorKind.AccessDenied, engine.LastError.Kind);
    }

    [Fact]
    public async Task Refused_preparation_faults_without_starting()
    {
        var factory = new FakeFactory();
        var engine = new TestEngine(factory, new EngineError(EngineErrorKind.ConflictDetected, "goodbyedpi"));

        Assert.False(await engine.StartAsync(Request));
        Assert.Empty(factory.Started);
        Assert.Equal(EngineErrorKind.ConflictDetected, engine.LastError.Kind);
    }

    [Fact]
    public async Task Crash_restarts_once_then_faults()
    {
        var factory = new FakeFactory();
        var engine = new TestEngine(factory);
        var faulted = new TaskCompletionSource();
        engine.StateChanged += (_, e) => { if (e.State == EngineState.Faulted) faulted.TrySetResult(); };

        await engine.StartAsync(Request);
        factory.Started[0].Exit(3);
        await WaitUntil(() => factory.Started.Count == 2 && engine.State == EngineState.Running);
        factory.Started[1].Exit(3);
        await faulted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(EngineErrorKind.CrashedRepeatedly, engine.LastError.Kind);
    }

    [Fact]
    public async Task Concurrent_starts_leave_one_process()
    {
        var factory = new FakeFactory();
        var engine = new TestEngine(factory);

        await Task.WhenAll(engine.StartAsync(Request), engine.StartAsync(Request), engine.StartAsync(Request));

        Assert.Equal(EngineState.Running, engine.State);
        Assert.Single(factory.Started, p => !p.HasExited);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++) await Task.Delay(20);
        Assert.True(condition());
    }
}

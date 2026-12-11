using Microsoft.Extensions.Logging;

namespace Ferrydpi.Core.Engines;

public sealed class EngineOptions
{
    /// <summary>A process that exits within this window counts as a failed start.</summary>
    public TimeSpan StartupGrace { get; init; } = TimeSpan.FromSeconds(2);

    public TimeSpan StopTimeout { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Automatic restarts after an unexpected exit before giving up.</summary>
    public int MaxRestarts { get; init; } = 1;
}

public sealed record EngineLaunch(string FileName, IReadOnlyList<string> Arguments, string WorkingDirectory);

/// <summary>Thrown by <see cref="ProcessEngine.PrepareAsync"/> when the engine must not be started.</summary>
public sealed class EnginePreparationException(EngineError error) : Exception(error.Detail)
{
    public EngineError Error { get; } = error;
}

/// <summary>
/// State machine shared by process-based engines (winws, ByeDPI). All transitions happen under one gate,
/// so double starts, stop-during-start and crash-during-stop are serialized.
/// </summary>
public abstract class ProcessEngine : IEngine
{
    private const int KeptOutputLines = 20;

    private readonly IEngineProcessFactory _factory;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Queue<string> _lastLines = new();
    private IEngineProcess? _process;
    private int _restarts;

    protected ProcessEngine(IEngineProcessFactory factory, ILogger logger, EngineOptions? options = null)
    {
        _factory = factory;
        Logger = logger;
        Options = options ?? new EngineOptions();
    }

    public event EventHandler<EngineStateChangedEventArgs>? StateChanged;

    public abstract string Id { get; }

    public EngineState State { get; private set; } = EngineState.Stopped;

    public EngineError LastError { get; private set; } = EngineError.None;

    public EngineRequest? CurrentRequest { get; private set; }

    public IReadOnlyList<string>? CommandLine { get; private set; }

    /// <summary>Process ids of engine processes we own (used to avoid flagging ourselves as a conflict).</summary>
    public int? ProcessId => _process is { HasExited: false } p ? p.Id : null;

    protected ILogger Logger { get; }

    protected EngineOptions Options { get; }

    public async Task<bool> StartAsync(EngineRequest request, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _restarts = 0;
            return await StartLockedAsync(request, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task StopAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await StopLockedAsync().ConfigureAwait(false);
            CurrentRequest = null;
            SetState(EngineState.Stopped, EngineError.None);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }

    /// <summary>Checks preconditions and builds the command. Throw <see cref="EnginePreparationException"/> to refuse.</summary>
    protected abstract Task<EngineLaunch> PrepareAsync(EngineRequest request, CancellationToken cancellationToken);

    private async Task<bool> StartLockedAsync(EngineRequest request, CancellationToken cancellationToken)
    {
        await StopLockedAsync().ConfigureAwait(false);
        CurrentRequest = request;
        SetState(EngineState.Starting, EngineError.None);

        EngineLaunch launch;
        try
        {
            launch = await PrepareAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (EnginePreparationException ex)
        {
            Logger.LogWarning("{Engine} not started: {Kind} {Detail}", Id, ex.Error.Kind, ex.Error.Detail);
            SetState(EngineState.Faulted, ex.Error);
            return false;
        }

        lock (_lastLines) _lastLines.Clear();
        CommandLine = [Path.GetFileName(launch.FileName), .. launch.Arguments];

        IEngineProcess process;
        try
        {
            process = _factory.Start(launch.FileName, launch.Arguments, launch.WorkingDirectory);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            Logger.LogError(ex, "{Engine} failed to launch", Id);
            SetState(EngineState.Faulted, new EngineError(EngineErrorKind.FileNotFound, ex.Message));
            return false;
        }

        process.OutputLine += OnOutputLine;
        Logger.LogInformation("{Engine} started (pid {Pid}): {Request}", Id, process.Id, request.Describe());
        Logger.LogDebug("{Engine} args: {Args}", Id, string.Join(' ', launch.Arguments));

        var exited = process.WaitForExitAsync(cancellationToken);
        var finished = await Task.WhenAny(exited, Task.Delay(Options.StartupGrace, cancellationToken)).ConfigureAwait(false);
        if (finished == exited || process.HasExited)
        {
            var kind = EngineErrorTranslator.Classify(SnapshotLines());
            var detail = $"exit code {SafeExitCode(process)}; {string.Join(" | ", SnapshotLines().TakeLast(3))}";
            Logger.LogError("{Engine} exited during startup: {Kind} {Detail}", Id, kind, detail);
            process.OutputLine -= OnOutputLine;
            process.Dispose();
            SetState(EngineState.Faulted, new EngineError(kind, detail));
            return false;
        }

        _process = process;
        process.Exited += OnExited;
        SetState(EngineState.Running, EngineError.None);
        return true;
    }

    private async Task StopLockedAsync()
    {
        var process = _process;
        if (process is null) return;

        _process = null;
        process.Exited -= OnExited;
        SetState(EngineState.Stopping, EngineError.None);
        process.Kill();
        try
        {
            using var timeout = new CancellationTokenSource(Options.StopTimeout);
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            Logger.LogWarning("{Engine} did not exit within {Timeout}", Id, Options.StopTimeout);
        }

        process.OutputLine -= OnOutputLine;
        process.Dispose();
        Logger.LogInformation("{Engine} stopped", Id);
    }

    private void OnExited(object? sender, EventArgs e) => _ = HandleUnexpectedExitAsync((IEngineProcess)sender!);

    private async Task HandleUnexpectedExitAsync(IEngineProcess process)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!ReferenceEquals(process, _process)) return; // Stopped or replaced meanwhile.

            _process = null;
            process.Exited -= OnExited;
            process.OutputLine -= OnOutputLine;
            var code = SafeExitCode(process);
            process.Dispose();
            Logger.LogWarning("{Engine} exited unexpectedly (code {Code})", Id, code);

            if (CurrentRequest is { } request && _restarts < Options.MaxRestarts)
            {
                _restarts++;
                Logger.LogInformation("{Engine} automatic restart {N}/{Max}", Id, _restarts, Options.MaxRestarts);
                if (await StartLockedAsync(request, CancellationToken.None).ConfigureAwait(false)) return;
            }

            SetState(EngineState.Faulted, new EngineError(EngineErrorKind.CrashedRepeatedly, $"exit code {code}"));
        }
        finally
        {
            _gate.Release();
        }
    }

    private void OnOutputLine(object? sender, string line)
    {
        Logger.LogInformation("[{Engine}] {Line}", Id, line);
        lock (_lastLines)
        {
            _lastLines.Enqueue(line);
            while (_lastLines.Count > KeptOutputLines) _lastLines.Dequeue();
        }
    }

    private List<string> SnapshotLines()
    {
        lock (_lastLines) return _lastLines.ToList();
    }

    private static int SafeExitCode(IEngineProcess process)
    {
        try
        {
            return process.HasExited ? process.ExitCode : -1;
        }
        catch (InvalidOperationException)
        {
            return -1;
        }
    }

    private void SetState(EngineState state, EngineError error)
    {
        State = state;
        LastError = error;
        StateChanged?.Invoke(this, new EngineStateChangedEventArgs(state, error));
    }
}

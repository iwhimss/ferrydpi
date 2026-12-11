using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Finder;
using Ferrydpi.Core.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Ipc;

/// <summary>
/// The UI side of the control pipe: looks like a local <see cref="IConnection"/>, forwards every call to the
/// service and keeps a cached copy of the service's state up to date from its events.
/// </summary>
public sealed class RemoteConnection : IConnection, IAsyncDisposable
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(60);

    private readonly NamedPipeClientStream _pipe;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _write = new(1, 1);
    private readonly ConcurrentDictionary<int, TaskCompletionSource<IpcMessage>> _pending = new();
    private readonly CancellationTokenSource _cts = new();
    private IpcSnapshot _snapshot;
    private int _nextId;
    private Task? _reader;

    private RemoteConnection(NamedPipeClientStream pipe, IpcSnapshot snapshot, ILogger logger)
    {
        _pipe = pipe;
        _snapshot = snapshot;
        _logger = logger;
    }

    public event EventHandler<CandidateReport>? CandidateTested;

    public event EventHandler<ConnectionStatus>? StatusChanged;

    public event EventHandler<FinderProgress>? FinderProgressChanged;

    public event EventHandler<FinderResult>? FinderCompleted;

    /// <summary>The service went away (stopped, crashed, uninstalled).</summary>
    public event EventHandler? Disconnected;

    public string Host => "service";

    public bool IsConnected => _pipe.IsConnected && !_cts.IsCancellationRequested;

    public ConnectionStatus Status => _snapshot.Status;

    public FinderResult? LastFinderResult => _snapshot.LastFinderResult;

    public bool IsSearching => _snapshot.IsSearching;

    public bool HasSavedStrategy => _snapshot.HasSavedStrategy;

    public EngineMode Mode => _snapshot.Mode;

    public string PrimaryProfileId => _snapshot.PrimaryProfileId;

    /// <summary>Connects and reads the current state, or returns null (no service, untrusted server, timeout).</summary>
    /// <param name="isTrustedServer">Gets the server's image path; protects against a fake pipe created before the service.</param>
    public static async Task<RemoteConnection?> TryConnectAsync(Func<string?, bool> isTrustedServer, TimeSpan timeout,
        string pipeName = PipeIdentity.ControlPipe, ILogger? logger = null)
    {
        logger ??= NullLogger.Instance;
        var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try
        {
            using var cts = new CancellationTokenSource(timeout);
            await pipe.ConnectAsync(cts.Token).ConfigureAwait(false);
            if (!isTrustedServer(PipeIdentity.ServerImage(pipe)))
            {
                logger.LogWarning("The control pipe is not served by the Ferrydpi service; ignoring it");
                await pipe.DisposeAsync().ConfigureAwait(false);
                return null;
            }

            var empty = new IpcSnapshot(ConnectionStatus.Stopped, false, false, EngineMode.Auto, "discord", null);
            var remote = new RemoteConnection(pipe, empty, logger);
            remote._reader = Task.Run(remote.ReadLoopAsync);
            var hello = await remote.SendAsync(new IpcMessage { Command = IpcCommand.GetStatus }, timeout).ConfigureAwait(false);
            if (hello?.Snapshot is null)
            {
                await remote.DisposeAsync().ConfigureAwait(false);
                return null;
            }

            remote._snapshot = hello.Snapshot;
            return remote;
        }
        catch (Exception ex) when (ex is OperationCanceledException or TimeoutException or IOException or UnauthorizedAccessException)
        {
            logger.LogDebug("Service pipe not available: {Error}", ex.GetType().Name);
            await pipe.DisposeAsync().ConfigureAwait(false);
            return null;
        }
    }

    public Task StartAsync(CancellationToken cancellationToken = default) => Command(IpcCommand.Start);

    public Task StopAsync() => Command(IpcCommand.Stop);

    public async Task<FinderResult?> SearchAsync(bool fullScan, CancellationToken cancellationToken = default)
    {
        // A search can take minutes; cancelling here asks the service to stop it.
        using var reg = cancellationToken.Register(CancelSearch);
        var response = await SendAsync(new IpcMessage { Command = IpcCommand.Search, FullScan = fullScan }, Timeout.InfiniteTimeSpan).ConfigureAwait(false);
        return response?.Result;
    }

    public Task StartVoiceOnlyAsync() => Command(IpcCommand.StartVoiceOnly);

    public async Task<FinderResult?> SearchProfileAsync(string profileId, bool fullScan)
    {
        var response = await SendAsync(new IpcMessage { Command = IpcCommand.SearchProfile, ProfileId = profileId, FullScan = fullScan }, Timeout.InfiniteTimeSpan).ConfigureAwait(false);
        return response?.Result;
    }

    public Task SearchAllAsync(bool fullScan) => SendAsync(new IpcMessage { Command = IpcCommand.SearchAll, FullScan = fullScan }, Timeout.InfiniteTimeSpan);

    public Task ApplyProfilesAsync() => Command(IpcCommand.ApplyProfiles);

    public Dns.DnsStatus Dns => _snapshot.Dns ?? Ferrydpi.Core.Dns.DnsStatus.Off;

    public Task SetDnsProtectionAsync(bool enabled, string providerId) =>
        SendAsync(new IpcMessage { Command = IpcCommand.SetDns, Enabled = enabled, ProviderId = providerId }, TimeSpan.FromSeconds(60));

    public async Task<string?> SaveTrialAsync(string? name) =>
        (await SendAsync(new IpcMessage { Command = IpcCommand.SaveTrial, Text = name }, CommandTimeout).ConfigureAwait(false))?.Value;

    public async Task<bool> RemoveUserStrategyAsync(string id) =>
        (await SendAsync(new IpcMessage { Command = IpcCommand.RemoveUserStrategy, Text = id }, CommandTimeout).ConfigureAwait(false))?.Ok == true;

    public async Task<int> ImportUserStrategiesAsync(string json) =>
        int.TryParse((await SendAsync(new IpcMessage { Command = IpcCommand.ImportStrategies, Text = json }, CommandTimeout).ConfigureAwait(false))?.Value, out var n) ? n : 0;

    public async Task<bool> TryStrategyAsync(Strategies.StrategyProtocol protocol, IReadOnlyList<string> args, CancellationToken cancellationToken = default)
    {
        var r = await SendAsync(new IpcMessage { Command = IpcCommand.TryStrategy, Protocol = protocol, Args = args.ToList() }, TimeSpan.FromSeconds(60)).ConfigureAwait(false);
        return r?.Ok == true;
    }

    public void CancelSearch() => _ = Command(IpcCommand.CancelSearch);

    public Task ConfirmVoiceAsync(bool works) => SendAsync(new IpcMessage { Command = IpcCommand.ConfirmVoice, Works = works }, CommandTimeout);

    public void ForgetSaved() => _ = Command(IpcCommand.ForgetSaved);

    public void SetMode(EngineMode mode)
    {
        _snapshot = _snapshot with { Mode = mode };
        _ = SendAsync(new IpcMessage { Command = IpcCommand.SetMode, Mode = mode }, CommandTimeout);
    }

    private Task Command(IpcCommand command) => SendAsync(new IpcMessage { Command = command }, CommandTimeout);

    private async Task<IpcMessage?> SendAsync(IpcMessage request, TimeSpan timeout)
    {
        if (!IsConnected) return null;
        request.Type = IpcMessageType.Request;
        request.Id = Interlocked.Increment(ref _nextId);
        var tcs = new TaskCompletionSource<IpcMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[request.Id] = tcs;
        try
        {
            var bytes = Encoding.UTF8.GetBytes(request.ToLine() + "\n");
            await _write.WaitAsync().ConfigureAwait(false);
            try
            {
                await _pipe.WriteAsync(bytes).ConfigureAwait(false);
                await _pipe.FlushAsync().ConfigureAwait(false);
            }
            finally
            {
                _write.Release();
            }

            var response = timeout == Timeout.InfiniteTimeSpan ? await tcs.Task.ConfigureAwait(false) : await tcs.Task.WaitAsync(timeout).ConfigureAwait(false);
            if (!response.Ok) _logger.LogWarning("Service rejected {Command}: {Error}", request.Command, response.Error);
            return response;
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or TimeoutException or OperationCanceledException)
        {
            _logger.LogWarning("Service command {Command} failed: {Error}", request.Command, ex.GetType().Name);
            return null;
        }
        finally
        {
            _pending.TryRemove(request.Id, out _);
        }
    }

    private async Task ReadLoopAsync()
    {
        try
        {
            using var reader = new StreamReader(_pipe, new UTF8Encoding(false), false, 4096, leaveOpen: true);
            while (!_cts.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(_cts.Token).ConfigureAwait(false);
                if (line is null) break;
                if (IpcMessage.Parse(line) is not { } message) continue;
                if (message.Type == IpcMessageType.Response)
                {
                    if (message.Snapshot is { } s) Apply(s, raise: false);
                    if (_pending.TryGetValue(message.Id, out var tcs)) tcs.TrySetResult(message);
                }
                else if (message.Type == IpcMessageType.Event)
                {
                    OnEvent(message);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
        {
        }

        foreach (var p in _pending.Values) p.TrySetCanceled();
        if (!_cts.IsCancellationRequested)
        {
            _logger.LogWarning("Lost the connection to the Ferrydpi service");
            _snapshot = _snapshot with { Status = new ConnectionStatus(ConnectionState.Error, ConnectionProblem.ServiceUnavailable), IsSearching = false };
            StatusChanged?.Invoke(this, _snapshot.Status);
            Disconnected?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnEvent(IpcMessage m)
    {
        switch (m.Event)
        {
            case IpcEventKind.Status when m.Snapshot is { } s:
                Apply(s, raise: true);
                break;
            case IpcEventKind.Progress when m.Progress is { } p:
                FinderProgressChanged?.Invoke(this, p);
                break;
            case IpcEventKind.Candidate when m.Candidate is { } c:
                CandidateTested?.Invoke(this, c);
                break;
            case IpcEventKind.FinderCompleted when m.Result is { } r:
                if (m.Snapshot is { } snap) Apply(snap, raise: false);
                FinderCompleted?.Invoke(this, r);
                break;
        }
    }

    private void Apply(IpcSnapshot snapshot, bool raise)
    {
        _snapshot = snapshot;
        if (raise) StatusChanged?.Invoke(this, snapshot.Status);
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        await _pipe.DisposeAsync().ConfigureAwait(false);
        if (_reader is not null) await _reader.ConfigureAwait(false);
        _cts.Dispose();
    }
}

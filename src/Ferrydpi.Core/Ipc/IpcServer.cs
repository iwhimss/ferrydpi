using System.IO.Pipes;
using System.Text;
using Ferrydpi.Core.Control;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Ipc;

/// <summary>
/// Runs in the service. Accepts a few UI connections on the control pipe, checks that each client is our
/// own Ferrydpi.exe, executes white-listed commands on the service's connection and pushes events back.
/// </summary>
public sealed class IpcServer : IAsyncDisposable
{
    private const int MaxClients = 4;

    private readonly IConnection _connection;
    private readonly Func<string?, bool> _isTrustedClient;
    private readonly string _pipeName;
    private readonly PipeSecurity? _security;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _cts = new();
    private readonly List<Client> _clients = new();
    private readonly object _lock = new();
    private Task? _acceptLoop;

    /// <param name="isTrustedClient">Gets the client's image path; returns false to drop the connection.</param>
    /// <param name="security">Pipe ACL; null only in tests (the default for the current user).</param>
    public IpcServer(IConnection connection, Func<string?, bool> isTrustedClient, string pipeName = PipeIdentity.ControlPipe,
        PipeSecurity? security = null, ILogger<IpcServer>? logger = null)
    {
        _connection = connection;
        _isTrustedClient = isTrustedClient;
        _pipeName = pipeName;
        _security = security;
        _logger = (ILogger?)logger ?? NullLogger.Instance;

        connection.StatusChanged += (_, _) => Broadcast(new IpcMessage { Type = IpcMessageType.Event, Event = IpcEventKind.Status, Snapshot = Snapshot() });
        connection.FinderProgressChanged += (_, p) => Broadcast(new IpcMessage { Type = IpcMessageType.Event, Event = IpcEventKind.Progress, Progress = p });
        connection.CandidateTested += (_, c) => Broadcast(new IpcMessage { Type = IpcMessageType.Event, Event = IpcEventKind.Candidate, Candidate = c });
        connection.FinderCompleted += (_, r) => Broadcast(new IpcMessage { Type = IpcMessageType.Event, Event = IpcEventKind.FinderCompleted, Result = r, Snapshot = Snapshot() });
    }

    public void Start() => _acceptLoop ??= Task.Run(() => AcceptLoopAsync(_cts.Token));

    public IpcSnapshot Snapshot() => new(_connection.Status, _connection.IsSearching, _connection.HasSavedStrategy, _connection.Mode,
        _connection.PrimaryProfileId, _connection.LastFinderResult, _connection.Dns);

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            NamedPipeServerStream pipe;
            try
            {
                pipe = _security is null
                    ? new NamedPipeServerStream(_pipeName, PipeDirection.InOut, MaxClients, PipeTransmissionMode.Byte, PipeOptions.Asynchronous)
                    : NamedPipeServerStreamAcl.Create(_pipeName, PipeDirection.InOut, MaxClients, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, _security);
                await pipe.WaitForConnectionAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (IOException ex)
            {
                // All instances busy; wait a little.
                _logger.LogDebug(ex, "Pipe accept failed");
                await Task.Delay(500, ct).ConfigureAwait(false);
                continue;
            }

            var image = PipeIdentity.ClientImage(pipe);
            if (!_isTrustedClient(image))
            {
                _logger.LogWarning("Rejected a pipe client that is not Ferrydpi ({Name})", Path.GetFileName(image) ?? "unknown");
                await pipe.DisposeAsync().ConfigureAwait(false);
                continue;
            }

            var client = new Client(pipe);
            lock (_lock) _clients.Add(client);
            _ = Task.Run(() => ServeAsync(client, ct), ct);
        }
    }

    private async Task ServeAsync(Client client, CancellationToken ct)
    {
        try
        {
            using var reader = new StreamReader(client.Pipe, new UTF8Encoding(false), false, 4096, leaveOpen: true);
            while (!ct.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                if (line is null) break;
                var request = IpcMessage.Parse(line);
                if (request is not { Type: IpcMessageType.Request, Command: { } command })
                {
                    _logger.LogWarning("Dropped a malformed pipe message");
                    break;
                }

                // Commands run in the order they were sent. Only a search runs alongside, so "cancel" still gets through.
                if (command is IpcCommand.Search or IpcCommand.SearchProfile or IpcCommand.SearchAll)
                {
                    _ = Task.Run(async () => await client.SendAsync(await ExecuteAsync(request.Id, command, request).ConfigureAwait(false)).ConfigureAwait(false), ct);
                }
                else
                {
                    await client.SendAsync(await ExecuteAsync(request.Id, command, request).ConfigureAwait(false)).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
        {
        }
        finally
        {
            lock (_lock) _clients.Remove(client);
            await client.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task<IpcMessage> ExecuteAsync(int id, IpcCommand command, IpcMessage request)
    {
        var response = new IpcMessage { Type = IpcMessageType.Response, Id = id, Ok = true };
        try
        {
            switch (command)
            {
                case IpcCommand.GetStatus: break;
                case IpcCommand.Start: await _connection.StartAsync().ConfigureAwait(false); break;
                case IpcCommand.Stop: await _connection.StopAsync().ConfigureAwait(false); break;
                case IpcCommand.Search: response.Result = await _connection.SearchAsync(request.FullScan == true).ConfigureAwait(false); break;
                case IpcCommand.CancelSearch: _connection.CancelSearch(); break;
                case IpcCommand.StartVoiceOnly: await _connection.StartVoiceOnlyAsync().ConfigureAwait(false); break;
                case IpcCommand.ConfirmVoice: await _connection.ConfirmVoiceAsync(request.Works == true).ConfigureAwait(false); break;
                case IpcCommand.ForgetSaved: _connection.ForgetSaved(); break;
                case IpcCommand.SetMode when request.Mode is { } mode && Enum.IsDefined(mode): _connection.SetMode(mode); break;
                case IpcCommand.SearchProfile when request.ProfileId is { } pid && Profiles.ProfileStore.IsValidId(pid):
                    response.Result = await _connection.SearchProfileAsync(pid, request.FullScan == true).ConfigureAwait(false);
                    break;
                case IpcCommand.SearchAll: await _connection.SearchAllAsync(request.FullScan == true).ConfigureAwait(false); break;
                case IpcCommand.ApplyProfiles: await _connection.ApplyProfilesAsync().ConfigureAwait(false); break;
                case IpcCommand.SetDns when request.Enabled is { } on && (!on || Dns.DohProvider.All.Any(p => p.Id == request.ProviderId)):
                    await _connection.SetDnsProtectionAsync(on, request.ProviderId ?? Dns.DohProvider.DefaultId).ConfigureAwait(false);
                    break;
                case IpcCommand.SaveTrial when request.Text is null or { Length: <= 60 }:
                    response.Value = await _connection.SaveTrialAsync(request.Text).ConfigureAwait(false);
                    response.Ok = response.Value is not null;
                    break;
                case IpcCommand.RemoveUserStrategy when request.Text is { Length: <= 40 } rid:
                    response.Ok = await _connection.RemoveUserStrategyAsync(rid).ConfigureAwait(false);
                    break;
                case IpcCommand.ImportStrategies when request.Text is { Length: > 0 and <= 65536 } doc:
                    response.Value = (await _connection.ImportUserStrategiesAsync(doc).ConfigureAwait(false)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    break;
                case IpcCommand.TryStrategy when request.Protocol is { } proto && request.Args is { Count: > 0 and <= 64 } args && args.All(x => x.Length <= 512):
                    response.Ok = await _connection.TryStrategyAsync(proto, args).ConfigureAwait(false);
                    break;
                default:
                    response.Ok = false;
                    response.Error = "unsupported";
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Pipe command {Command} failed", command);
            response.Ok = false;
            response.Error = ex.GetType().Name;
        }

        response.Snapshot = Snapshot();
        return response;
    }

    private void Broadcast(IpcMessage message)
    {
        Client[] targets;
        lock (_lock) targets = _clients.ToArray();
        foreach (var c in targets) _ = c.SendAsync(message);
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        Client[] all;
        lock (_lock) all = _clients.ToArray();
        foreach (var c in all) await c.DisposeAsync().ConfigureAwait(false);
        if (_acceptLoop is not null)
        {
            try
            {
                await _acceptLoop.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        _cts.Dispose();
    }

    private sealed class Client(NamedPipeServerStream pipe) : IAsyncDisposable
    {
        private readonly SemaphoreSlim _write = new(1, 1);

        public NamedPipeServerStream Pipe { get; } = pipe;

        public async Task SendAsync(IpcMessage message)
        {
            var bytes = Encoding.UTF8.GetBytes(message.ToLine() + "\n");
            await _write.WaitAsync().ConfigureAwait(false);
            try
            {
                await Pipe.WriteAsync(bytes).ConfigureAwait(false);
                await Pipe.FlushAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
            {
            }
            finally
            {
                _write.Release();
            }
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await Pipe.DisposeAsync().ConfigureAwait(false);
            }
            catch (IOException)
            {
            }
        }
    }
}

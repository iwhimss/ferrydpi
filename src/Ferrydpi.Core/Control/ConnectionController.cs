using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Engines.ByeDpi;
using Ferrydpi.Core.Engines.Zapret;
using Ferrydpi.Core.Finder;
using Ferrydpi.Core.Network;
using Ferrydpi.Core.Probes;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Strategies;
using Microsoft.Extensions.Logging;

namespace Ferrydpi.Core.Control;

public enum ConnectionState { Stopped, Searching, Starting, Connected, Error }

public enum ConnectionProblem
{
    None,

    /// <summary>The saved strategy no longer passes the quick check.</summary>
    StrategyStale,

    NothingWorked,

    /// <summary>The engine itself cannot run; see <see cref="ConnectionStatus.EngineError"/>.</summary>
    Engine,

    /// <summary>The Windows service is installed but cannot be reached.</summary>
    ServiceUnavailable,
}

public sealed record ConnectionStatus(
    ConnectionState State,
    ConnectionProblem Problem = ConnectionProblem.None,
    EngineError? EngineError = null,
    bool? MessagesOk = null,
    bool? VoiceConfirmed = null,
    bool VoiceAvailable = false,
    bool NoBlock = false,
    bool Partial = false,
    IReadOnlyList<string>? StrategyIds = null,
    string? Engine = null,
    System.Net.IPEndPoint? Proxy = null,
    EngineError? FellBackFrom = null)
{
    public static readonly ConnectionStatus Stopped = new(ConnectionState.Stopped);

    /// <summary>Connected through the ByeDPI proxy: only programs started through it are unblocked.</summary>
    public bool IsSafeMode => Engine == ByeDpiEngine.EngineId;
}

/// <summary>
/// One place that turns user intent (start, stop, search, "voice works?") into engine + finder actions.
/// Used by the UI now and by the background service in v0.3. All public operations are serialized.
/// </summary>
public sealed class ConnectionController : IConnection
{
    private readonly IReadOnlyList<IEngine> _engines;
    private IEngine _engine;
    private readonly StrategyFinder _finder;
    private readonly StrategyCatalog _catalog;
    private readonly ProfileStore _profiles;
    private readonly SettingsStore _settings;
    private readonly StrategyMemory _memory;
    private readonly AsnResolver _asn;
    private readonly ILogger<ConnectionController> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationTokenSource? _searchCts;

    public ConnectionController(
        IEnumerable<IEngine> engines,
        StrategyFinder finder,
        StrategyCatalog catalog,
        ProfileStore profiles,
        SettingsStore settings,
        StrategyMemory memory,
        AsnResolver asn,
        ILogger<ConnectionController> logger)
    {
        _engines = engines.ToList();
        _engine = _engines.First();
        _finder = finder;
        _catalog = catalog;
        _profiles = profiles;
        _settings = settings;
        _memory = memory;
        _asn = asn;
        _logger = logger;
        foreach (var e in _engines) e.StateChanged += OnEngineStateChanged;
        _finder.CandidateTested += (_, r) => CandidateTested?.Invoke(this, r);
    }

    public event EventHandler<CandidateReport>? CandidateTested;

    public event EventHandler<ConnectionStatus>? StatusChanged;

    public event EventHandler<FinderProgress>? FinderProgressChanged;

    public event EventHandler<FinderResult>? FinderCompleted;

    public ConnectionStatus Status { get; private set; } = ConnectionStatus.Stopped;

    public FinderResult? LastFinderResult { get; private set; }

    /// <summary>The engine in use now, or last used.</summary>
    public IEngine Engine => _engine;

    public EngineMode Mode => _settings.Current.EngineMode;

    /// <summary>Engines allowed by the current mode, in the order to try them.</summary>
    public IReadOnlyList<string> EngineOrder => Mode switch
    {
        EngineMode.SafeOnly => [ByeDpiEngine.EngineId],
        EngineMode.SafeFirst => [ByeDpiEngine.EngineId, ZapretEngine.EngineId],
        _ => [ZapretEngine.EngineId, ByeDpiEngine.EngineId],
    };

    public void SetMode(EngineMode mode) => _settings.Update(s => s.EngineMode = mode);

    public bool IsSearching => _searchCts is not null;

    public Profile Primary => _profiles.Get(_settings.Current.EnabledProfiles.FirstOrDefault() ?? "discord");

    public string Host => "local";

    public string PrimaryProfileId => Primary.Id;

    public bool HasSavedStrategy => Saved(Primary) is { IsEmpty: false };

    /// <summary>Start with the saved strategy (quick-verified), or search first when there is none.</summary>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        var saved = Saved(Primary);
        if (saved is null || saved.IsEmpty)
        {
            await SearchAsync(fullScan: false, cancellationToken).ConfigureAwait(false);
            return;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Publish(new ConnectionStatus(ConnectionState.Starting));
            await Use(SavedEngineId(Primary)).ConfigureAwait(false);
            if (!await _engine.StartAsync(Request(Primary, saved), cancellationToken).ConfigureAwait(false))
            {
                Publish(new ConnectionStatus(ConnectionState.Error, ConnectionProblem.Engine, _engine.LastError, Engine: _engine.Id));
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(1.5), cancellationToken).ConfigureAwait(false);
            var ok = await _finder.QuickVerifyAsync(Primary, new ProbeContext { Socks5 = _engine.ProxyEndpoint }, cancellationToken).ConfigureAwait(false);
            if (!ok)
            {
                _logger.LogWarning("Saved strategy failed the quick check");
                await _engine.StopAsync().ConfigureAwait(false);
                Publish(new ConnectionStatus(ConnectionState.Error, ConnectionProblem.StrategyStale));
                return;
            }

            Publish(Connected(saved, messagesOk: true, partial: false));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task StopAsync()
    {
        CancelSearch();
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            foreach (var e in _engines) await e.StopAsync().ConfigureAwait(false);
            Publish(ConnectionStatus.Stopped);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Runs the finder; on success saves and starts the chosen strategies.</summary>
    public async Task<FinderResult?> SearchAsync(bool fullScan, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _searchCts = cts;
        try
        {
            Publish(new ConnectionStatus(ConnectionState.Searching));
            var asn = await _asn.ResolveAsync(cancellationToken: cts.Token).ConfigureAwait(false);
            var options = new FinderOptions { Asn = asn?.Asn, OperatorTag = asn?.Operator?.Tag, FullScan = fullScan, Engines = EngineOrder };
            var result = await _finder.FindAsync(Primary, options, new SyncProgress(p => FinderProgressChanged?.Invoke(this, p)), cts.Token).ConfigureAwait(false);
            LastFinderResult = result;
            FinderCompleted?.Invoke(this, result);

            switch (result.Outcome)
            {
                case FinderOutcome.Found or FinderOutcome.Partial:
                    await Use(result.Engine!).ConfigureAwait(false);
                    Save(Primary, result.Strategies, asn?.Asn);
                    Publish(new ConnectionStatus(ConnectionState.Starting));
                    if (await _engine.StartAsync(Request(Primary, result.Strategies), CancellationToken.None).ConfigureAwait(false))
                    {
                        Publish(Connected(result.Strategies, messagesOk: result.Outcome == FinderOutcome.Found, partial: result.Outcome == FinderOutcome.Partial) with { FellBackFrom = result.FellBack ? result.EngineError : null });
                    }
                    else
                    {
                        Publish(new ConnectionStatus(ConnectionState.Error, ConnectionProblem.Engine, _engine.LastError, Engine: _engine.Id));
                    }

                    break;
                case FinderOutcome.NoBlock:
                    Publish(ConnectionStatus.Stopped with { NoBlock = true });
                    break;
                case FinderOutcome.EngineFailed:
                    Publish(new ConnectionStatus(ConnectionState.Error, ConnectionProblem.Engine, result.EngineError));
                    break;
                case FinderOutcome.NothingWorked:
                    Publish(new ConnectionStatus(ConnectionState.Error, ConnectionProblem.NothingWorked, result.EngineError));
                    break;
                default:
                    Publish(ConnectionStatus.Stopped);
                    break;
            }

            return result;
        }
        finally
        {
            _searchCts = null;
            _gate.Release();
        }
    }

    /// <summary>Start anyway after "no block" (e.g. for voice only).</summary>
    public async Task StartVoiceOnlyAsync()
    {
        if (Mode == EngineMode.SafeOnly) return; // Voice needs zapret.
        var voice = _finder.ChooseVoice(Primary, new FinderOptions { Asn = _asn.Current?.Asn });
        if (voice is null) return;
        var set = new StrategySet(null, null, voice);
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await Use(ZapretEngine.EngineId).ConfigureAwait(false);
            Save(Primary, set, _asn.Current?.Asn);
            if (await _engine.StartAsync(Request(Primary, set)).ConfigureAwait(false)) Publish(Connected(set, true, false));
            else Publish(new ConnectionStatus(ConnectionState.Error, ConnectionProblem.Engine, _engine.LastError, Engine: _engine.Id));
        }
        finally
        {
            _gate.Release();
        }
    }

    public void CancelSearch() => _searchCts?.Cancel();

    /// <summary>The user's answer to "Does voice work in Discord?". "No" moves to the next voice strategy.</summary>
    public async Task ConfirmVoiceAsync(bool works)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var current = Saved(Primary);
            if (current?.Voice is not { } voice) return;
            var asn = _asn.Current?.Asn;
            _memory.RecordUserConfirmation(asn, voice.Id, works);
            if (works)
            {
                Publish(Status with { VoiceConfirmed = true });
                return;
            }

            var next = _finder.ChooseVoice(Primary, new FinderOptions { Asn = asn }, skip: voice.Id);
            if (next is null || next.Id == voice.Id)
            {
                Publish(Status with { VoiceConfirmed = false });
                return;
            }

            var set = current with { Voice = next };
            Save(Primary, set, asn);
            if (_engine.State == EngineState.Running && await _engine.StartAsync(Request(Primary, set)).ConfigureAwait(false))
            {
                Publish(Connected(set, Status.MessagesOk ?? true, Status.Partial));
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>The saved strategies, if their engine is allowed by the current mode.</summary>
    public StrategySet? Saved(Profile profile)
    {
        if (!_settings.Current.SelectedStrategies.TryGetValue(profile.Id, out var sel)) return null;
        if (!EngineOrder.Contains(sel.Engine) || _engines.All(e => e.Id != sel.Engine)) return null;
        Strategy? Pick(StrategyProtocol p) => sel.StrategyIds.Select(_catalog.Find).FirstOrDefault(s => s is not null && s.Protocol == p);
        var set = new StrategySet(Pick(StrategyProtocol.TcpTls), Pick(StrategyProtocol.UdpQuic), Pick(StrategyProtocol.UdpVoice));
        return set.IsEmpty ? null : set;
    }

    public void ForgetSaved()
    {
        _settings.Update(s => s.SelectedStrategies.Remove(Primary.Id));
    }

    private string SavedEngineId(Profile profile) =>
        _settings.Current.SelectedStrategies.TryGetValue(profile.Id, out var sel) ? sel.Engine : ZapretEngine.EngineId;

    /// <summary>Switches the active engine; the other engines are stopped so only one runs.</summary>
    private async Task Use(string engineId)
    {
        var next = _engines.FirstOrDefault(e => e.Id == engineId) ?? _engines[0];
        foreach (var e in _engines.Where(e => e != next)) await e.StopAsync().ConfigureAwait(false);
        _engine = next;
    }

    private void Save(Profile profile, StrategySet set, string? asn) =>
        _settings.Update(s => s.SelectedStrategies[profile.Id] = new SelectedStrategy
        {
            Engine = _engine.Id,
            StrategyIds = set.Ids.ToList(),
            SelectedAt = DateTimeOffset.UtcNow,
            Asn = asn,
        });

    private ConnectionStatus Connected(StrategySet set, bool messagesOk, bool partial)
    {
        bool? voiceConfirmed = set.Voice is { } v ? _memory.Get(_asn.Current?.Asn, v.Id)?.UserConfirmed : null;
        return new ConnectionStatus(ConnectionState.Connected, MessagesOk: messagesOk, VoiceConfirmed: voiceConfirmed, VoiceAvailable: set.Voice is not null,
            Partial: partial, StrategyIds: set.Ids, Engine: _engine.Id, Proxy: _engine.ProxyEndpoint);
    }

    private static EngineRequest Request(Profile profile, StrategySet set) => new([new ProfileRun(profile, set)]);

    private void OnEngineStateChanged(object? sender, EngineStateChangedEventArgs e)
    {
        // Engine crashed on its own while we thought we were connected.
        if (sender == _engine && e.State == EngineState.Faulted && Status.State == ConnectionState.Connected && !IsSearching)
        {
            Publish(new ConnectionStatus(ConnectionState.Error, ConnectionProblem.Engine, e.Error, Engine: _engine.Id));
        }
    }

    private void Publish(ConnectionStatus status)
    {
        Status = status;
        StatusChanged?.Invoke(this, status);
    }

    private sealed class SyncProgress(Action<FinderProgress> report) : IProgress<FinderProgress>
    {
        public void Report(FinderProgress value) => report(value);
    }
}

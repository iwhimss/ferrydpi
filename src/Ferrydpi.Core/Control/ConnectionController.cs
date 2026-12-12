using Ferrydpi.Core.Dns;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Engines.ByeDpi;
using Ferrydpi.Core.Engines.Zapret;
using Ferrydpi.Core.Finder;
using Ferrydpi.Core.GameCompat;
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

    /// <summary>The system DNS gives block-page answers; DNS protection fixes it, not a strategy.</summary>
    DnsPoisoned,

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
    EngineError? FellBackFrom = null,
    IReadOnlyList<string>? ActiveProfiles = null,
    Health.HealthReport? Health = null,
    string? GameMode = null,
    string? Command = null)
{
    public static readonly ConnectionStatus Stopped = new(ConnectionState.Stopped);

    /// <summary>Connected through the ByeDPI proxy: only programs started through it are unblocked.</summary>
    public bool IsSafeMode => Engine == ByeDpiEngine.EngineId;
}

/// <summary>
/// One place that turns user intent (start, stop, search, "voice works?") into engine + finder actions.
/// Used by the UI now and by the background service in v0.3. All public operations are serialized.
/// </summary>
public sealed class ConnectionController : IConnection, IGameModeTarget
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
        ILogger<ConnectionController> logger,
        DnsProtection? dns = null,
        Health.HealthHistory? healthHistory = null,
        HttpClient? internetHttp = null,
        Func<bool>? removeDriver = null,
        UserStrategyStore? userStrategies = null)
    {
        _removeDriver = removeDriver;
        _userStrategies = userStrategies;
        _dns = dns;
        if (dns is not null) dns.Changed += (_, _) => OnDnsChanged();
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
        var http = internetHttp ?? new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        _healthHistory = healthHistory;
        _health = new Health.HealthMonitor(
            ct => _finder.QuickVerifyAsync(Primary, new ProbeContext { Socks5 = _engine.ProxyEndpoint }, ct),
            ct => Health.InternetCheck.RunAsync(http, ct),
            () => TimeSpan.FromMinutes(Math.Max(0, _settings.Current.HealthCheckMinutes)),
            healthHistory, logger);
        _health.Changed += (_, r) => OnHealth(r);
        settings.Changed += (_, s) => OnHealthSettings(s);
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

    private readonly DnsProtection? _dns;

    public DnsStatus Dns => _dns?.Status ?? DnsStatus.Off;

    public async Task SetDnsProtectionAsync(bool enabled, string providerId)
    {
        var id = DohProvider.All.Any(p => p.Id == providerId) ? providerId : DohProvider.DefaultId;
        _settings.Update(s =>
        {
            s.DnsProtection = enabled;
            s.DnsProvider = id;
        });
        if (_dns is null) return;
        if (enabled) await _dns.EnableAsync(id).ConfigureAwait(false);
        else await _dns.RestoreAsync().ConfigureAwait(false);
    }

    /// <summary>At start of the process that owns the engine: undo leftovers, then re-enable if the user wants it.</summary>
    public Task InitializeDnsAsync() =>
        _dns?.StartupAsync(_settings.Current.DnsProtection, _settings.Current.DnsProvider) ?? Task.CompletedTask;

    /// <summary>The owning process is exiting: the forwarder dies with it, so DNS goes back now (the choice stays saved).</summary>
    public Task ShutdownDnsAsync() => _dns?.RestoreAsync() ?? Task.CompletedTask;

    public bool IsSearching => _searchCts is not null;

    public Profile Primary => EnabledProfiles.FirstOrDefault() ?? _profiles.Get("discord");

    /// <summary>Enabled profiles in the user's order; unknown ids are skipped.</summary>
    public IReadOnlyList<Profile> EnabledProfiles =>
        _settings.Current.EnabledProfiles.Distinct(StringComparer.Ordinal).Select(_profiles.Find).Where(p => p is not null).ToList()!;

    /// <summary>Hosts of a later enabled profile that an earlier one already handles.</summary>
    public IReadOnlyList<HostConflict> ProfileConflicts => ProfileStore.Conflicts(EnabledProfiles);

    public string Host => "local";

    public string PrimaryProfileId => Primary.Id;

    public bool HasSavedStrategy => Saved(Primary) is { IsEmpty: false };

    /// <summary>Start with the saved strategy (quick-verified), or search first when there is none.</summary>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (InBlockingGameMode)
        {
            if (_gameAction == GameAction.SafeMode) await StartSafeForGameAsync().ConfigureAwait(false);
            else Publish(ConnectionStatus.Stopped);
            return;
        }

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
            LogConflicts();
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

    /// <summary>
    /// Advanced mode: runs the saved strategies with one protocol's arguments replaced, then quick-checks.
    /// Nothing is saved; the arguments go through the same allow-list as every catalog strategy.
    /// </summary>
    public async Task<bool> TryStrategyAsync(StrategyProtocol protocol, IReadOnlyList<string> args, CancellationToken cancellationToken = default)
    {
        if (InBlockingGameMode) return false;
        var saved = Saved(Primary) ?? new StrategySet(null, null, null);
        var engineId = SavedEngineId(Primary);
        var trial = new Strategy { Id = "try-" + protocol.ToString().ToLowerInvariant(), Engine = engineId, Protocol = protocol, Args = args.ToList() };
        try
        {
            if (engineId == ByeDpiEngine.EngineId) ByeDpiArgumentBuilder.Validated(trial);
            else WinwsArgumentBuilder.Validated(trial, protocol);
        }
        catch (StrategyValidationException ex)
        {
            _logger.LogInformation("Trial strategy rejected: {Reason}", ex.Message);
            return false;
        }

        var set = protocol switch
        {
            StrategyProtocol.TcpTls => saved with { Tcp = trial },
            StrategyProtocol.UdpQuic => saved with { Quic = trial },
            _ => saved with { Voice = trial },
        };
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Publish(new ConnectionStatus(ConnectionState.Starting));
            await Use(engineId).ConfigureAwait(false);
            if (!await _engine.StartAsync(Request(Primary, set), cancellationToken).ConfigureAwait(false))
            {
                Publish(new ConnectionStatus(ConnectionState.Error, ConnectionProblem.Engine, _engine.LastError, Engine: _engine.Id));
                return false;
            }

            await Task.Delay(TimeSpan.FromSeconds(1.5), cancellationToken).ConfigureAwait(false);
            var ok = await _finder.QuickVerifyAsync(Primary, new ProbeContext { Socks5 = _engine.ProxyEndpoint }, cancellationToken).ConfigureAwait(false);
            _lastTrial = ok ? trial : null;
            Publish(Connected(set, messagesOk: ok, partial: !ok));
            return ok;
        }
        finally
        {
            _gate.Release();
        }
    }

    private readonly UserStrategyStore? _userStrategies;
    private Strategy? _lastTrial;

    /// <summary>Keeps the last passing trial as the user's own strategy and makes it the saved choice for its protocol.</summary>
    public async Task<string?> SaveTrialAsync(string? name)
    {
        if (_userStrategies is null || _lastTrial is not { } trial) return null;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            var label = string.IsNullOrWhiteSpace(name) ? null : new LocalizedText { En = name, Tr = name };
            var stored = _userStrategies.Add(new Strategy { Engine = trial.Engine, Protocol = trial.Protocol, Args = trial.Args, Name = label });
            if (stored is null) return null;
            _catalog.SetUserStrategies(_userStrategies.All);
            var saved = Saved(Primary) ?? new StrategySet(null, null, null);
            var set = stored.Protocol switch
            {
                StrategyProtocol.TcpTls => saved with { Tcp = stored },
                StrategyProtocol.UdpQuic => saved with { Quic = stored },
                _ => saved with { Voice = stored },
            };
            Save(Primary, set, _asn.Current?.Asn);
            _lastTrial = null;
            if (Status.State == ConnectionState.Connected) Publish(Connected(set, messagesOk: true, partial: false));
            return stored.Id;
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<bool> RemoveUserStrategyAsync(string id) =>
        Task.FromResult(id.StartsWith(UserStrategyStore.IdPrefix, StringComparison.Ordinal) && _userStrategies?.Remove(id) == true);

    /// <summary>Imports a shared .ferrystrategy; every entry is validated. Returns how many were added.</summary>
    public Task<int> ImportUserStrategiesAsync(string json)
    {
        if (_userStrategies is null) return Task.FromResult(0);
        try
        {
            return Task.FromResult(_userStrategies.Import(json).Count);
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidDataException)
        {
            _logger.LogInformation("Strategy import rejected: {Reason}", ex.Message);
            return Task.FromResult(0);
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

    /// <summary>Runs the finder for the primary profile; on success saves and starts the chosen strategies.</summary>
    public Task<FinderResult?> SearchAsync(bool fullScan, CancellationToken cancellationToken = default) =>
        SearchCoreAsync(Primary, fullScan, [], cancellationToken);

    public Task<FinderResult?> SearchProfileAsync(string profileId, bool fullScan) =>
        (_profiles.Find(profileId) ?? ReloadAndFind(profileId)) is { } profile ? SearchCoreAsync(profile, fullScan, [], CancellationToken.None) : Task.FromResult<FinderResult?>(null);

    private Profile? ReloadAndFind(string id)
    {
        _profiles.Reload();
        return _profiles.Find(id);
    }

    public async Task SearchAllAsync(bool fullScan)
    {
        var preferred = new HashSet<string>(StringComparer.Ordinal);
        foreach (var profile in EnabledProfiles)
        {
            var result = await SearchCoreAsync(profile, fullScan, preferred, CancellationToken.None).ConfigureAwait(false);
            if (result is null || result.Outcome == FinderOutcome.Cancelled) break;
            if (result.Strategies.Tcp is { } tcp) preferred.Add(tcp.Id);
        }
    }

    public async Task ApplyProfilesAsync()
    {
        _settings.ReloadIfChanged();
        _profiles.Reload();
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            LogConflicts();
            if (_engine.State != EngineState.Running || IsSearching) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var request = BuildRequest(_engine.Id, null, null);
            if (request is null)
            {
                await _engine.StopAsync().ConfigureAwait(false);
                Publish(ConnectionStatus.Stopped);
                return;
            }

            if (request.Profiles[0].Profile.Id != Status.ActiveProfiles?.FirstOrDefault() && _engine.Id != ZapretEngine.EngineId)
            {
                // Safe mode serves only the primary profile; a new primary needs its own engine choice.
                await _engine.StopAsync().ConfigureAwait(false);
                Publish(ConnectionStatus.Stopped);
                return;
            }

            var ok = await _engine.StartAsync(request).ConfigureAwait(false);
            _logger.LogInformation("Profiles applied in {Ms} ms: {Request}", sw.ElapsedMilliseconds, request.Describe());
            if (ok) Publish(Status with { ActiveProfiles = request.Profiles.Select(r => r.Profile.Id).ToList(), StrategyIds = request.Profiles.SelectMany(r => r.Strategies.Ids).ToList() });
            else Publish(new ConnectionStatus(ConnectionState.Error, ConnectionProblem.Engine, _engine.LastError, Engine: _engine.Id));
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<FinderResult?> SearchCoreAsync(Profile profile, bool fullScan, IReadOnlyCollection<string> preferred, CancellationToken cancellationToken, bool dnsReapplied = false)
    {
        // In safe game mode the search may still run, but only with ByeDPI (no driver) and without replacing the
        // saved strategy. "Stop" game mode keeps everything off until the game closes.
        var gameSafe = InBlockingGameMode && _gameAction == GameAction.SafeMode;
        if (InBlockingGameMode && !gameSafe)
        {
            _logger.LogInformation("Search skipped: game mode ({Name}) is active", _gameMode);
            return null;
        }

        var isPrimary = profile.Id == Primary.Id;
        var engines = profile.Options.RequiresZapret || !isPrimary ? EngineOrder.Where(e => e == ZapretEngine.EngineId).ToList() : EngineOrder;
        if (gameSafe) engines = isPrimary && !profile.Options.RequiresZapret ? [ByeDpiEngine.EngineId] : [];
        if (engines.Count == 0)
        {
            _logger.LogInformation("{Profile} needs zapret, which the engine mode does not allow", profile.Id);
            return null;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _searchCts = cts;
        _searching = (profile, fullScan);
        var reapplyDns = false;
        FinderResult result;
        try
        {
            Publish(new ConnectionStatus(ConnectionState.Searching));
            var asn = await _asn.ResolveAsync(cancellationToken: cts.Token).ConfigureAwait(false);
            var others = BuildRequest(ZapretEngine.EngineId, null, null)?.Profiles.Where(r => r.Profile.Id != profile.Id).ToList() ?? [];
            var options = new FinderOptions
            {
                Asn = asn?.Asn, OperatorTag = asn?.Operator?.Tag, FullScan = fullScan, Engines = engines,
                OtherRuns = others, PreferredStrategyIds = preferred,
                // With protection on, poisoned answers mean it stopped working (e.g. someone reset the adapter DNS):
                // every candidate would fail, so stop and repair it instead of trying them all.
                StopOnDnsPoison = _dns is not null,
            };
            result = await _finder.FindAsync(profile, options, new SyncProgress(p => FinderProgressChanged?.Invoke(this, p)), cts.Token).ConfigureAwait(false);
            LastFinderResult = result;
            FinderCompleted?.Invoke(this, result);

            switch (result.Outcome)
            {
                case FinderOutcome.Found or FinderOutcome.Partial:
                    await Use(result.Engine!).ConfigureAwait(false);
                    if (!gameSafe) Save(profile, result.Strategies, asn?.Asn);
                    Publish(new ConnectionStatus(ConnectionState.Starting));
                    if (await _engine.StartAsync(Request(profile, result.Strategies), CancellationToken.None).ConfigureAwait(false))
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
                case FinderOutcome.DnsPoisoned when !dnsReapplied && _dns?.Status.State == DnsProtectionState.On:
                    reapplyDns = true; // After the gate is released, below.
                    break;
                case FinderOutcome.DnsPoisoned:
                    Publish(new ConnectionStatus(ConnectionState.Error, ConnectionProblem.DnsPoisoned));
                    break;
                default:
                    Publish(ConnectionStatus.Stopped);
                    break;
            }
        }
        finally
        {
            _searchCts = null;
            _searching = null;
            _gate.Release();
        }

        if (!reapplyDns) return result;
        _logger.LogWarning("DNS answers are poisoned although DNS protection is on; applying it again");
        await _dns!.EnableAsync(_settings.Current.DnsProvider).ConfigureAwait(false);
        await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false); // Let the adapter settle.
        return await SearchCoreAsync(profile, fullScan, preferred, cancellationToken, dnsReapplied: true).ConfigureAwait(false);
    }

    private (Profile Profile, bool FullScan)? _searching;
    private int _dnsRestartPending;

    /// <summary>
    /// DNS protection switched while a search runs: the probes already done used the old DNS, so their results
    /// (and a "found" right after the switch) mean nothing. Cancel and search again once.
    /// </summary>
    private void OnDnsChanged()
    {
        StatusChanged?.Invoke(this, Status);
        if (_searching is not { } current || Interlocked.Exchange(ref _dnsRestartPending, 1) == 1) return;
        _logger.LogInformation("DNS changed during the search; starting it again");
        CancelSearch();
        _ = Task.Run(async () =>
        {
            try
            {
                // Let the adapter settings settle before the new baseline.
                await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
                await SearchCoreAsync(current.Profile, current.FullScan, [], CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or HttpRequestException or OperationCanceledException)
            {
                _logger.LogWarning(ex, "Search restart after a DNS change failed");
            }
            finally
            {
                Interlocked.Exchange(ref _dnsRestartPending, 0);
            }
        });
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
        var request = _engine.CurrentRequest;
        return new ConnectionStatus(ConnectionState.Connected, MessagesOk: messagesOk, VoiceConfirmed: voiceConfirmed, VoiceAvailable: set.Voice is not null,
            Partial: partial, StrategyIds: request?.Profiles.SelectMany(r => r.Strategies.Ids).ToList() ?? set.Ids, Engine: _engine.Id, Proxy: _engine.ProxyEndpoint,
            ActiveProfiles: request?.Profiles.Select(r => r.Profile.Id).ToList());
    }

    /// <summary>The engine request for the current engine, with <paramref name="set"/> for <paramref name="profile"/>.</summary>
    private EngineRequest Request(Profile profile, StrategySet set) =>
        BuildRequest(_engine.Id, profile, set) ?? new EngineRequest([new ProfileRun(profile, set)]);

    /// <summary>
    /// zapret runs every enabled profile that has saved zapret strategies, in the user's order (the first matching
    /// winws section wins). ByeDPI serves the primary profile only. Null when there is nothing to run.
    /// </summary>
    internal EngineRequest? BuildRequest(string engineId, Profile? profile, StrategySet? set)
    {
        var runs = new List<ProfileRun>();
        var enabled = EnabledProfiles;
        foreach (var p in enabled)
        {
            if (engineId != ZapretEngine.EngineId && p.Id != Primary.Id) continue;
            if (engineId != ZapretEngine.EngineId && p.Options.RequiresZapret) continue;
            StrategySet? s = p.Id == profile?.Id ? set : (SavedEngineId(p) == engineId ? Saved(p) : null);
            if (s is { IsEmpty: false }) runs.Add(new ProfileRun(p, s));
        }

        // A profile that is searched or started while not (yet) enabled still runs, after the enabled ones.
        if (profile is not null && set is { IsEmpty: false } && runs.All(r => r.Profile.Id != profile.Id)) runs.Add(new ProfileRun(profile, set));
        return runs.Count == 0 ? null : new EngineRequest(runs);
    }

    private void LogConflicts()
    {
        foreach (var c in ProfileConflicts) _logger.LogWarning("{Host} of profile {Loser} is handled by {Winner}", c.Host, c.Loser, c.Winner);
    }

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
        status = status with { GameMode = _gameMode };
        if (status.State == ConnectionState.Connected && _engine.CommandLine is { } cmd) status = status with { Command = CommandText.Format(cmd) };
        if (status.State == ConnectionState.Connected)
        {
            if (!_health.IsRunning) _health.Start();
            if (status.Health is null && _health.IsRunning) status = status with { Health = _health.Report };
        }
        else if (_health.IsRunning)
        {
            _health.Stop();
        }

        Status = status;
        StatusChanged?.Invoke(this, status);
    }

    // ---------- game mode ----------
    private readonly Func<bool>? _removeDriver;
    private string? _gameMode;
    private GameAction _gameAction;
    private bool _gameWasRunning;

    /// <summary>An anti-cheat runs and the chosen action keeps WinDivert unloaded.</summary>
    private bool InBlockingGameMode => _gameMode is not null && _gameAction != GameAction.WarnOnly;

    public async Task EnterGameModeAsync(GameAction action, string name)
    {
        _gameMode = name;
        _gameAction = action;
        if (action == GameAction.WarnOnly)
        {
            Publish(Status);
            return;
        }

        _gameWasRunning = Status.State is ConnectionState.Connected or ConnectionState.Starting or ConnectionState.Searching;
        CancelSearch();
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            foreach (var e in _engines) await e.StopAsync().ConfigureAwait(false);
            if (_removeDriver is not null && !_removeDriver()) _logger.LogWarning("Game mode: the WinDivert driver could not be removed (another program may use it)");
            Publish(ConnectionStatus.Stopped);
        }
        finally
        {
            _gate.Release();
        }

        if (action == GameAction.SafeMode && _gameWasRunning) await StartSafeForGameAsync().ConfigureAwait(false);
    }

    public async Task ExitGameModeAsync()
    {
        var action = _gameAction;
        var wasRunning = _gameWasRunning;
        _gameMode = null;
        _gameWasRunning = false;
        if (action == GameAction.WarnOnly)
        {
            Publish(Status);
            return;
        }

        await StopAsync().ConfigureAwait(false);
        if (wasRunning) await StartAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Discord messages through ByeDPI (no driver) while the game runs. The user's saved strategy is not replaced:
    /// a saved ByeDPI strategy is tried first, then the best ByeDPI candidates for this network.
    /// </summary>
    private async Task StartSafeForGameAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            Publish(new ConnectionStatus(ConnectionState.Starting));
            await Use(ByeDpiEngine.EngineId).ConfigureAwait(false);
            var candidates = new List<StrategySet>();
            if (SavedEngineId(Primary) == ByeDpiEngine.EngineId && Saved(Primary) is { IsEmpty: false } saved) candidates.Add(saved);
            var list = _catalog.For(ByeDpiEngine.EngineId, StrategyProtocol.TcpTls).Where(s => s.AppliesTo(Primary.Id)).ToList();
            candidates.AddRange(_finder.Order(list, new FinderOptions { Asn = _asn.Current?.Asn }, Primary.Id).Take(3).Select(s => new StrategySet(s, null, null)));

            foreach (var set in candidates)
            {
                if (!await _engine.StartAsync(new EngineRequest([new ProfileRun(Primary, set)])).ConfigureAwait(false)) continue;
                await Task.Delay(TimeSpan.FromSeconds(1.5)).ConfigureAwait(false);
                if (await _finder.QuickVerifyAsync(Primary, new ProbeContext { Socks5 = _engine.ProxyEndpoint }).ConfigureAwait(false))
                {
                    Publish(Connected(set, messagesOk: true, partial: false));
                    return;
                }

                await _engine.StopAsync().ConfigureAwait(false);
            }

            Publish(new ConnectionStatus(ConnectionState.Error, ConnectionProblem.NothingWorked));
        }
        finally
        {
            _gate.Release();
        }
    }

    // ---------- health ----------
    private readonly Health.HealthMonitor _health;

    public Health.HealthHistory HealthHistory => _healthHistory ??= new Health.HealthHistory();

    private Health.HealthHistory? _healthHistory;

    /// <summary>Network change, wake-up, unlock: check again in a few seconds.</summary>
    public void TriggerHealthCheck() => _health.TriggerSoon();

    private void OnHealth(Health.HealthReport report)
    {
        if (Status.State != ConnectionState.Connected) return;
        var wasBroken = Status.Health?.State == Health.HealthState.Broken;
        if (report.State == Health.HealthState.Broken && !wasBroken && _engine.CurrentRequest is { } request)
        {
            // The next search tries the second best strategy first.
            var primary = request.Profiles.FirstOrDefault(r => r.Profile.Id == Primary.Id);
            if (primary?.Strategies.Tcp is { } tcp) _memory.Record(_asn.Current?.Asn, tcp.Id, passed: false, Primary.Id);
            _logger.LogWarning("Health: the running strategy stopped working");
        }

        Publish(Status with { Health = report });
    }

    private void OnHealthSettings(AppSettings s)
    {
        if (Status.State != ConnectionState.Connected) return;
        if (s.HealthCheckMinutes <= 0 && _health.IsRunning)
        {
            _health.Stop();
            Publish(Status with { Health = null });
        }
        else if (s.HealthCheckMinutes > 0 && !_health.IsRunning)
        {
            _health.Start();
        }
    }

    private sealed class SyncProgress(Action<FinderProgress> report) : IProgress<FinderProgress>
    {
        public void Report(FinderProgress value) => report(value);
    }
}

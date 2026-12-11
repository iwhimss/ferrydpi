using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Dns;

public enum DnsProtectionState { Off, On, Failed }

public enum DnsProtectionError { None, PortInUse, ApplyFailed, RestoreFailed }

/// <summary>What the UI shows: "Protected: Cloudflare", or why not.</summary>
public sealed record DnsStatus(
    DnsProtectionState State,
    string? ProviderId = null,
    string? Mode = null,
    int Adapters = 0,
    DnsProtectionError Error = DnsProtectionError.None,
    bool PendingRestore = false)
{
    public static readonly DnsStatus Off = new(DnsProtectionState.Off);
}

/// <summary>
/// Turns DNS protection on and off. Every change is written to the ledger first; turning off (or a failure half way)
/// restores from it. Windows 11 uses its own DoH client, Windows 10 the loopback forwarder. New networks (another
/// Wi-Fi) are covered as they appear.
/// </summary>
public sealed class DnsProtection : IAsyncDisposable
{
    public const string NativeMode = "native";
    public const string ForwarderMode = "forwarder";

    private readonly DnsLedger _ledger;
    private readonly IAdapterDns _adapters;
    private readonly Win11NativeDoh? _native;
    private readonly Func<IReadOnlyList<DohProvider>, IDnsResolver> _resolverFactory;
    private readonly int _forwarderPort;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private LocalDohForwarder? _forwarder;
    private IDnsResolver? _resolver;
    private Timer? _networkTimer;
    private bool _watching;

    public DnsProtection(
        DnsLedger ledger,
        IAdapterDns adapters,
        Win11NativeDoh? native,
        ILogger<DnsProtection>? logger = null,
        Func<IReadOnlyList<DohProvider>, IDnsResolver>? resolverFactory = null,
        int forwarderPort = 53)
    {
        _ledger = ledger;
        _adapters = adapters;
        _native = native;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        _resolverFactory = resolverFactory ?? (chain => new CachingResolver(new DohResolver(chain)));
        _forwarderPort = forwarderPort;
        Status = DnsStatus.Off with { PendingRestore = ledger.HasPendingChanges };
    }

    public event EventHandler<DnsStatus>? Changed;

    public DnsStatus Status { get; private set; }

    public string Mode => _native is not null ? NativeMode : ForwarderMode;

    /// <summary>
    /// At start: whatever a previous run left (it may have died with protection on) is undone first, then
    /// protection is turned on again if the user wants it.
    /// </summary>
    public async Task StartupAsync(bool enabled, string providerId)
    {
        if (_ledger.HasPendingChanges)
        {
            _logger.LogWarning("DNS changes from an earlier run found; restoring");
            await RestoreAsync().ConfigureAwait(false);
        }

        if (enabled && Status.State != DnsProtectionState.Failed) await EnableAsync(providerId).ConfigureAwait(false);
    }

    public async Task<DnsStatus> EnableAsync(string providerId)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (Status.State == DnsProtectionState.On)
            {
                RestoreCore();
                await StopForwarderAsync().ConfigureAwait(false);
            }
            var chain = DohProvider.Chain(providerId);

            if (_native is null)
            {
                _resolver = _resolverFactory(chain);
                _forwarder = new LocalDohForwarder(_resolver, _forwarderPort);
                try
                {
                    _forwarder.Start();
                }
                catch (DnsPortInUseException ex)
                {
                    _logger.LogWarning("DNS protection not started: {Reason}", ex.Message);
                    await StopForwarderAsync().ConfigureAwait(false);
                    return Set(new DnsStatus(DnsProtectionState.Failed, chain[0].Id, Mode, Error: DnsProtectionError.PortInUse));
                }
            }

            _ledger.Update(s =>
            {
                s.Mode = Mode;
                s.ProviderId = chain[0].Id;
            });

            try
            {
                if (_native is not null)
                {
                    foreach (var p in chain)
                    {
                        var added = _native.Register(p);
                        _ledger.Update(s => s.AddedDohServers.AddRange(added.Except(s.AddedDohServers)));
                    }
                }

                var count = CoverNewAdapters(chain);
                StartWatching();
                _logger.LogInformation("DNS protection on: {Provider} ({Mode}, {Count} adapters)", chain[0].Id, Mode, count);
                return Set(new DnsStatus(DnsProtectionState.On, chain[0].Id, Mode, count));
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or NetworkInformationException)
            {
                _logger.LogWarning(ex, "DNS protection could not be applied; undoing");
                var failed = RestoreCore();
                await StopForwarderAsync().ConfigureAwait(false);
                return Set(new DnsStatus(DnsProtectionState.Failed, chain[0].Id, Mode,
                    Error: failed.Count > 0 ? DnsProtectionError.RestoreFailed : DnsProtectionError.ApplyFailed, PendingRestore: failed.Count > 0));
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Turns protection off and puts every adapter back exactly as it was ("restore settings" too).</summary>
    public async Task<DnsStatus> RestoreAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            StopWatching();
            var failed = RestoreCore();
            await StopForwarderAsync().ConfigureAwait(false);
            if (failed.Count > 0)
            {
                _logger.LogWarning("DNS restore incomplete for {Count} adapters; will retry at next start", failed.Count);
                return Set(new DnsStatus(DnsProtectionState.Failed, Error: DnsProtectionError.RestoreFailed, PendingRestore: true));
            }

            _logger.LogInformation("DNS settings restored");
            return Set(DnsStatus.Off);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>A new network appeared while protection is on: back it up and cover it.</summary>
    public async Task RefreshAdaptersAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (Status.State != DnsProtectionState.On) return;
            var count = CoverNewAdapters(DohProvider.Chain(Status.ProviderId));
            if (count != Status.Adapters) Set(Status with { Adapters = count });
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or NetworkInformationException)
        {
            _logger.LogWarning(ex, "Could not cover a new network adapter");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        StopWatching();
        await StopForwarderAsync().ConfigureAwait(false);
        _gate.Dispose();
    }

    /// <summary>Servers each adapter is pointed at: the loopback forwarder, or the providers' own addresses (Windows 11 upgrades them to DoH).</summary>
    internal (List<string> V4, List<string> V6) Targets(IReadOnlyList<DohProvider> chain)
    {
        if (_native is null) return (["127.0.0.1"], _forwarder?.Endpoints.Any(e => e.AddressFamily == AddressFamily.InterNetworkV6) == true ? ["::1"] : []);
        var v4 = chain.SelectMany(p => p.BootstrapAddresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork).Take(1)).Select(a => a.ToString()).ToList();
        var v6 = chain.SelectMany(p => p.BootstrapAddresses.Where(a => a.AddressFamily == AddressFamily.InterNetworkV6).Take(1)).Select(a => a.ToString()).ToList();
        return (v4, v6);
    }

    private int CoverNewAdapters(IReadOnlyList<DohProvider> chain)
    {
        var (v4, v6) = Targets(chain);
        var known = _ledger.Read()?.Adapters.Select(a => a.InterfaceId).ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        foreach (var id in _adapters.EligibleAdapters())
        {
            if (known.Contains(id)) continue;
            var backup = _adapters.Read(id);
            _ledger.Update(s => s.Adapters.Add(backup)); // backup before the change
            _adapters.Apply(id, v4, v6);
            known.Add(id);
        }

        return known.Count;
    }

    private List<string> RestoreCore() => DnsRestore.Run(_ledger, _adapters, _native).ToList();

    private async Task StopForwarderAsync()
    {
        if (_forwarder is not null) await _forwarder.StopAsync().ConfigureAwait(false);
        _forwarder = null;
        (_resolver as IDisposable)?.Dispose();
        _resolver = null;
    }

    private void StartWatching()
    {
        if (_watching) return;
        _watching = true;
        NetworkChange.NetworkAddressChanged += OnNetworkChanged;
    }

    private void StopWatching()
    {
        if (!_watching) return;
        _watching = false;
        NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
        _networkTimer?.Dispose();
        _networkTimer = null;
    }

    // Address changes come in bursts while a network connects; act once it settles.
    private void OnNetworkChanged(object? sender, EventArgs e)
    {
        _networkTimer?.Dispose();
        _networkTimer = new Timer(_ => _ = RefreshAdaptersAsync(), null, TimeSpan.FromSeconds(3), Timeout.InfiniteTimeSpan);
    }

    private DnsStatus Set(DnsStatus status)
    {
        Status = status;
        Changed?.Invoke(this, status);
        return status;
    }
}

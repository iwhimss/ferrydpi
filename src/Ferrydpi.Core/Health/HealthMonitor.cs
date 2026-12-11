using System.Net.NetworkInformation;
using Ferrydpi.Core.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Health;

public sealed record HealthEntry(DateTimeOffset At, HealthOutcome Outcome, HealthState State);

/// <summary>Results of the last 24 hours (state/health-history.json), for the diagnostic report.</summary>
public sealed class HealthHistory(string? path = null, Func<DateTimeOffset>? clock = null)
{
    private static readonly TimeSpan Keep = TimeSpan.FromHours(24);
    private readonly object _gate = new();
    private readonly Func<DateTimeOffset> _now = clock ?? (() => DateTimeOffset.Now);
    private List<HealthEntry>? _entries;

    public IReadOnlyList<HealthEntry> Entries
    {
        get
        {
            lock (_gate) return Load().Where(e => _now() - e.At <= Keep).ToList();
        }
    }

    public void Add(HealthEntry entry)
    {
        lock (_gate)
        {
            var list = Load();
            list.Add(entry);
            list.RemoveAll(e => _now() - e.At > Keep);
            if (path is not null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                AtomicFile.WriteJson(path, list);
            }
        }
    }

    /// <summary>"pass 140, fail 2, no-internet 1; last broken 12:40" style lines for the report.</summary>
    public IEnumerable<KeyValuePair<string, string>> Summary()
    {
        var list = Entries;
        yield return new("Health checks (24h)", list.Count == 0 ? "none"
            : string.Join(", ", list.GroupBy(e => e.Outcome).Select(g => $"{g.Key} {g.Count()}")));
        if (list.LastOrDefault(e => e.State == HealthState.Broken) is { } b)
        {
            yield return new("Health last broken", b.At.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    private List<HealthEntry> Load() =>
        _entries ??= (path is not null && File.Exists(path) ? AtomicFile.ReadJson<List<HealthEntry>>(path) : null) ?? new List<HealthEntry>();
}

/// <summary>
/// While the engine runs: a light check (TLS + gateway) every few minutes, plus one soon after a network change or
/// wake-up. A failing check is only blamed on the strategy when a neutral endpoint (Windows' own connectivity test)
/// still answers.
/// </summary>
public sealed class HealthMonitor : IDisposable
{
    public static readonly TimeSpan TriggerDelay = TimeSpan.FromSeconds(5);

    private readonly Func<CancellationToken, Task<bool>> _strategyCheck;
    private readonly Func<CancellationToken, Task<bool>> _internetCheck;
    private readonly Func<TimeSpan> _interval;
    private readonly HealthHistory _history;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly ILogger _logger;
    private readonly HealthPolicy _policy = new();
    private readonly object _gate = new();
    private CancellationTokenSource? _run;
    private CancellationTokenSource? _wait;
    private Task? _loop;

    public HealthMonitor(
        Func<CancellationToken, Task<bool>> strategyCheck,
        Func<CancellationToken, Task<bool>> internetCheck,
        Func<TimeSpan> interval,
        HealthHistory? history = null,
        ILogger? logger = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _strategyCheck = strategyCheck;
        _internetCheck = internetCheck;
        _interval = interval;
        _history = history ?? new HealthHistory();
        _logger = logger ?? NullLogger.Instance;
        _delay = delay ?? Task.Delay;
    }

    public event EventHandler<HealthReport>? Changed;

    public HealthReport Report { get; private set; } = HealthReport.Unknown;

    public bool IsRunning => _run is not null;

    /// <summary>Zero = health checks are off.</summary>
    public TimeSpan Interval => _interval();

    public void Start(TimeSpan? firstDelay = null)
    {
        lock (_gate)
        {
            if (_run is not null || Interval <= TimeSpan.Zero) return;
            _policy.Reset();
            Report = HealthReport.Unknown;
            _run = new CancellationTokenSource();
            var token = _run.Token;
            _loop = Task.Run(() => LoopAsync(firstDelay ?? Interval, token));
            NetworkChange.NetworkAddressChanged += OnNetworkChanged;
        }
    }

    public void Stop()
    {
        Task? loop;
        lock (_gate)
        {
            if (_run is null) return;
            NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
            _run.Cancel();
            _run.Dispose();
            _run = null;
            loop = _loop;
            _loop = null;
        }

        try
        {
            loop?.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
        }

        Set(HealthReport.Unknown);
    }

    /// <summary>Network change, wake-up, unlock: one check in a few seconds instead of waiting for the interval.</summary>
    public void TriggerSoon()
    {
        lock (_gate)
        {
            if (_run is null) return;
            _nextOverride = TriggerDelay;
            _wait?.Cancel();
        }
    }

    public void Dispose() => Stop();

    private TimeSpan? _nextOverride;

    /// <summary>One check, exposed for tests and the loop.</summary>
    internal async Task<HealthOutcome> CheckOnceAsync(CancellationToken ct)
    {
        HealthOutcome outcome;
        if (await SafeAsync(_strategyCheck, ct).ConfigureAwait(false)) outcome = HealthOutcome.Pass;
        else outcome = NetworkInterface.GetIsNetworkAvailable() && await SafeAsync(_internetCheck, ct).ConfigureAwait(false)
            ? HealthOutcome.Fail
            : HealthOutcome.NoInternet;
        return outcome;
    }

    /// <summary>Applies one outcome to the policy, records it and returns the wait before the next check.</summary>
    internal TimeSpan Apply(HealthOutcome outcome)
    {
        var interval = Interval <= TimeSpan.Zero ? TimeSpan.FromMinutes(10) : Interval;
        var (state, next) = _policy.OnResult(outcome, interval);
        var now = DateTimeOffset.Now;
        _history.Add(new HealthEntry(now, outcome, state));
        if (state != Report.State) _logger.LogInformation("Health: {Outcome} -> {State}", outcome, state);
        Set(new HealthReport(state, now, _policy.Failures));
        return next;
    }

    private async Task LoopAsync(TimeSpan first, CancellationToken ct)
    {
        var wait = first;
        while (!ct.IsCancellationRequested)
        {
            CancellationTokenSource waitCts;
            lock (_gate)
            {
                _wait = waitCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            }

            try
            {
                await _delay(wait, waitCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // TriggerSoon: wait the short delay instead.
                lock (_gate)
                {
                    wait = _nextOverride ?? TriggerDelay;
                    _nextOverride = null;
                }

                waitCts.Dispose();
                continue;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                lock (_gate)
                {
                    if (_wait == waitCts) _wait = null;
                }
            }

            waitCts.Dispose();
            HealthOutcome outcome;
            try
            {
                outcome = await CheckOnceAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            wait = Apply(outcome);
        }
    }

    private static async Task<bool> SafeAsync(Func<CancellationToken, Task<bool>> check, CancellationToken ct)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            return await check(timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or System.Net.Sockets.SocketException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            return false;
        }
    }

    private void OnNetworkChanged(object? sender, EventArgs e) => TriggerSoon();

    private void Set(HealthReport report)
    {
        Report = report;
        Changed?.Invoke(this, report);
    }
}

/// <summary>The same neutral endpoint Windows uses for "No internet" in the taskbar. Not blocked, not Discord.</summary>
public static class InternetCheck
{
    public static readonly Uri Endpoint = new("http://www.msftconnecttest.com/connecttest.txt");

    public static async Task<bool> RunAsync(HttpClient http, CancellationToken ct)
    {
        using var response = await http.GetAsync(Endpoint, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return false;
        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return body.StartsWith("Microsoft Connect Test", StringComparison.Ordinal);
    }
}

using System.Diagnostics;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Probes;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Strategies;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Finder;

public enum FinderOutcome
{
    /// <summary>A strategy passed every automatic test.</summary>
    Found,

    /// <summary>Best candidate passed only some tests (e.g. web but not gateway).</summary>
    Partial,

    /// <summary>Everything already works without an engine.</summary>
    NoBlock,

    NothingWorked,

    /// <summary>The engine itself could not run (not elevated, integrity, conflict, driver).</summary>
    EngineFailed,

    Cancelled,
}

public enum FinderPhase { Baseline, Tcp, Done }

public sealed record FinderProgress(
    FinderPhase Phase,
    int Index,
    int Count,
    string? StrategyId,
    TimeSpan Elapsed,
    TimeSpan? Remaining);

public sealed record CandidateReport(string StrategyId, int Cost, IReadOnlyList<ProbeResult> Probes)
{
    public int PassedCount => Probes.Count(p => p.Passed);

    public bool AllPassed => Probes.Count > 0 && Probes.All(p => p.Passed);
}

public sealed record FinderResult(
    FinderOutcome Outcome,
    StrategySet Strategies,
    IReadOnlyList<ProbeResult> Probes,
    IReadOnlyList<ProbeResult> Baseline,
    IReadOnlyList<CandidateReport> Tried,
    TimeSpan Elapsed,
    EngineError? EngineError = null)
{
    /// <summary>Voice cannot be verified automatically; the UI asks the user when this is true.</summary>
    public bool VoiceNeedsConfirmation => Strategies.Voice is not null;
}

public sealed class FinderOptions
{
    public string Engine { get; init; } = "zapret";

    public string? Asn { get; init; }

    /// <summary>Operator tag (e.g. "ttnet") used to prefer tagged strategies.</summary>
    public string? OperatorTag { get; init; }

    public TimeSpan Warmup { get; init; } = TimeSpan.FromSeconds(1.5);

    /// <summary>"Search for a better one": ignore memory, try every candidate, choose the lightest that passes.</summary>
    public bool FullScan { get; init; }

    public ProbeContext ProbeContext { get; init; } = new();
}

/// <summary>
/// Tries strategies on the user's own connection. TCP strategies are tested with automatic probes;
/// the voice strategy is chosen from memory/cost and confirmed by the user (see VoiceProbe).
/// The engine is always stopped when the finder returns.
/// </summary>
public sealed class StrategyFinder(
    IEngine engine,
    StrategyCatalog catalog,
    IEnumerable<IProbe> probes,
    StrategyMemory memory,
    ILogger<StrategyFinder>? logger = null)
{
    private static readonly EngineErrorKind[] FatalErrors =
    [
        EngineErrorKind.NotElevated, EngineErrorKind.IntegrityFailed, EngineErrorKind.ConflictDetected,
        EngineErrorKind.DriverLoadFailed, EngineErrorKind.AccessDenied, EngineErrorKind.FileNotFound,
    ];

    private readonly IReadOnlyList<IProbe> _probes = probes.ToList();

    /// <summary>Raised after each candidate is tested (live list in the UI).</summary>
    public event EventHandler<CandidateReport>? CandidateTested;
    private readonly ILogger _logger = (ILogger?)logger ?? NullLogger.Instance;

    public async Task<FinderResult> FindAsync(Profile profile, FinderOptions options, IProgress<FinderProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        var tried = new List<CandidateReport>();
        var baseline = new List<ProbeResult>();
        var voice = ChooseVoice(profile, options);
        try
        {
            await engine.StopAsync().ConfigureAwait(false);
            progress?.Report(new FinderProgress(FinderPhase.Baseline, 0, 0, null, sw.Elapsed, null));

            baseline.AddRange(await RunProbesAsync(profile, options.ProbeContext, includeDns: true, cancellationToken).ConfigureAwait(false));
            _logger.LogInformation("Baseline: {Results}", string.Join(", ", baseline));
            var baselineTcp = baseline.Where(p => p.Kind != ProbeKind.Dns).ToList();
            if (baselineTcp.Count > 0 && baselineTcp.All(p => p.Passed))
            {
                return Done(FinderOutcome.NoBlock, new StrategySet(null, null, voice), baselineTcp);
            }

            var candidates = Order(catalog.For(options.Engine, StrategyProtocol.TcpTls), options);
            CandidateReport? best = null;
            Strategy? bestStrategy = null;
            for (var i = 0; i < candidates.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var candidate = candidates[i];
                TimeSpan? remaining = i == 0 ? null : TimeSpan.FromTicks(sw.Elapsed.Ticks / (i + 1) * (candidates.Count - i));
                progress?.Report(new FinderProgress(FinderPhase.Tcp, i + 1, candidates.Count, candidate.Id, sw.Elapsed, remaining));

                var request = new EngineRequest([new ProfileRun(profile, new StrategySet(candidate, null, null))]);
                if (!await engine.StartAsync(request, cancellationToken).ConfigureAwait(false))
                {
                    var error = engine.LastError;
                    if (FatalErrors.Contains(error.Kind))
                    {
                        _logger.LogWarning("Finder stopped: engine cannot run ({Kind})", error.Kind);
                        return Done(FinderOutcome.EngineFailed, new StrategySet(null, null, null), [], error);
                    }

                    _logger.LogInformation("Candidate {Id} did not start ({Kind}); skipping", candidate.Id, error.Kind);
                    continue;
                }

                await Task.Delay(options.Warmup, cancellationToken).ConfigureAwait(false);
                var results = await RunProbesAsync(profile, options.ProbeContext, includeDns: false, cancellationToken).ConfigureAwait(false);
                await engine.StopAsync().ConfigureAwait(false);

                var report = new CandidateReport(candidate.Id, candidate.Cost, results);
                tried.Add(report);
                CandidateTested?.Invoke(this, report);
                memory.Record(options.Asn, candidate.Id, report.AllPassed);
                _logger.LogInformation("Candidate {Id}: {Results}", candidate.Id, string.Join(", ", results));

                if (Better(report, best))
                {
                    best = report;
                    bestStrategy = candidate;
                }

                if (report.AllPassed && !options.FullScan) break;
            }

            if (best is null || best.PassedCount == 0)
            {
                return Done(FinderOutcome.NothingWorked, new StrategySet(null, null, null), []);
            }

            return Done(best.AllPassed ? FinderOutcome.Found : FinderOutcome.Partial, new StrategySet(bestStrategy, null, voice), best.Probes);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation("Finder cancelled after {Count} candidates", tried.Count);
            return Done(FinderOutcome.Cancelled, new StrategySet(null, null, null), []);
        }
        finally
        {
            await engine.StopAsync().ConfigureAwait(false);
        }

        FinderResult Done(FinderOutcome outcome, StrategySet set, IReadOnlyList<ProbeResult> results, EngineError? error = null)
        {
            progress?.Report(new FinderProgress(FinderPhase.Done, tried.Count, tried.Count, set.Tcp?.Id, sw.Elapsed, TimeSpan.Zero));
            _logger.LogInformation("Finder finished: {Outcome} [{Ids}] in {Elapsed}", outcome, string.Join(", ", set.Ids), sw.Elapsed);
            return new FinderResult(outcome, set, results, baseline, tried, sw.Elapsed, error);
        }
    }

    /// <summary>Light check for a saved strategy while the engine runs: TLS + gateway only.</summary>
    public async Task<bool> QuickVerifyAsync(Profile profile, ProbeContext context, CancellationToken cancellationToken = default)
    {
        var quick = _probes.Where(p => p.Kind is ProbeKind.Tls or ProbeKind.Gateway && p.AppliesTo(profile)).ToList();
        var results = await Task.WhenAll(quick.Select(p => p.RunAsync(profile, context, cancellationToken))).ConfigureAwait(false);
        _logger.LogInformation("Quick verify {Profile}: {Results}", profile.Id, string.Join(", ", results.AsEnumerable()));
        return results.All(r => r.Passed);
    }

    /// <summary>Memory successes for this ASN first, then operator tag, then cost.</summary>
    internal IReadOnlyList<Strategy> Order(IReadOnlyList<Strategy> strategies, FinderOptions options)
    {
        if (options.FullScan) return strategies.OrderBy(s => s.Cost).ThenBy(s => s.Id, StringComparer.Ordinal).ToList();

        return strategies
            .Select(s => (s, m: memory.Get(options.Asn, s.Id)))
            .OrderByDescending(x => x.m is { Successes: > 0, LastPassed: true })
            .ThenByDescending(x => x.m?.Successes ?? 0)
            .ThenByDescending(x => options.OperatorTag is not null && x.s.Tags.Contains(options.OperatorTag))
            .ThenBy(x => x.m is { LastPassed: false } ? 1 : 0)
            .ThenBy(x => x.s.Cost)
            .ThenBy(x => x.s.Id, StringComparer.Ordinal)
            .Select(x => x.s)
            .ToList();
    }

    /// <summary>A voice strategy the user confirmed on this network, else the next one not rejected, cheapest first.</summary>
    public Strategy? ChooseVoice(Profile profile, FinderOptions options, string? skip = null)
    {
        if (profile.Traffic.Voice is null) return null;
        var list = catalog.For(options.Engine, StrategyProtocol.UdpVoice);
        var confirmed = list.FirstOrDefault(s => memory.Get(options.Asn, s.Id)?.UserConfirmed == true && s.Id != skip);
        if (confirmed is not null) return confirmed;
        var afterSkip = skip is null ? list : list.SkipWhile(s => s.Id != skip).Skip(1).ToList();
        return afterSkip.FirstOrDefault(s => memory.Get(options.Asn, s.Id)?.UserConfirmed != false) ?? list.FirstOrDefault();
    }

    private async Task<IReadOnlyList<ProbeResult>> RunProbesAsync(Profile profile, ProbeContext context, bool includeDns, CancellationToken ct)
    {
        var selected = _probes.Where(p => p.AppliesTo(profile) && p.Kind != ProbeKind.Voice && (includeDns || p.Kind != ProbeKind.Dns));
        return await Task.WhenAll(selected.Select(p => p.RunAsync(profile, context, ct))).ConfigureAwait(false);
    }

    private static bool Better(CandidateReport report, CandidateReport? best) =>
        best is null || report.PassedCount > best.PassedCount || (report.PassedCount == best.PassedCount && report.Cost < best.Cost && !best.AllPassed);
}

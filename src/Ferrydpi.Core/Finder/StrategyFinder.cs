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

    /// <summary>
    /// The system DNS gives block-page answers and DNS protection is off: no strategy can help until DNS is fixed,
    /// so the search stops after the baseline instead of trying every candidate.
    /// </summary>
    DnsPoisoned,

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

public sealed record CandidateReport(string StrategyId, int Cost, IReadOnlyList<ProbeResult> Probes, string Engine = "zapret")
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
    EngineError? EngineError = null,
    string? Engine = null)
{
    /// <summary>True when the result came from a later engine because an earlier one could not run at all.</summary>
    public bool FellBack => EngineError is not null && Engine is not null && Strategies.Tcp is not null;

    /// <summary>Voice cannot be verified automatically; the UI asks the user when this is true.</summary>
    public bool VoiceNeedsConfirmation => Strategies.Voice is not null;

    /// <summary>The system DNS gave a block-page answer (or none while DoH had one): DNS protection is worth suggesting.</summary>
    public bool DnsPoisoned => Baseline.Any(p => p.Kind == ProbeKind.Dns && p.Reason == "poisoned");
}

public sealed class FinderOptions
{
    /// <summary>Engines to try, in order. Engines that are not installed are skipped.</summary>
    public IReadOnlyList<string> Engines { get; init; } = ["zapret", "byedpi"];

    public string? Asn { get; init; }

    /// <summary>Operator tag (e.g. "ttnet") used to prefer tagged strategies.</summary>
    public string? OperatorTag { get; init; }

    public TimeSpan Warmup { get; init; } = TimeSpan.FromSeconds(1.5);

    /// <summary>"Search for a better one": ignore memory, try every candidate, choose the lightest that passes.</summary>
    public bool FullScan { get; init; }

    /// <summary>Stop with <see cref="FinderOutcome.DnsPoisoned"/> when the baseline DNS answer is a block page.</summary>
    public bool StopOnDnsPoison { get; init; }

    /// <summary>
    /// Other enabled profiles with their saved strategies. They keep running next to every candidate (zapret only),
    /// so searching for one service does not cut the others.
    /// </summary>
    public IReadOnlyList<ProfileRun> OtherRuns { get; init; } = [];

    /// <summary>Strategies that already work for another profile on this network: tried first ("search all").</summary>
    public IReadOnlyCollection<string> PreferredStrategyIds { get; init; } = [];

    public ProbeContext ProbeContext { get; init; } = new();
}

/// <summary>
/// Tries strategies on the user's own connection. TCP strategies are tested with automatic probes,
/// engine by engine (zapret first, then ByeDPI unless the settings say otherwise); an engine that
/// cannot run at all hands over to the next one. The voice strategy (zapret only) is chosen from
/// memory/cost and confirmed by the user. Every engine is stopped when the finder returns.
/// </summary>
public sealed class StrategyFinder(
    IEnumerable<IEngine> engines,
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
    private readonly IReadOnlyList<IEngine> _engines = engines.ToList();

    /// <summary>Raised after each candidate is tested (live list in the UI).</summary>
    public event EventHandler<CandidateReport>? CandidateTested;
    private readonly ILogger _logger = (ILogger?)logger ?? NullLogger.Instance;

    public async Task<FinderResult> FindAsync(Profile profile, FinderOptions options, IProgress<FinderProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        var tried = new List<CandidateReport>();
        var baseline = new List<ProbeResult>();
        EngineError? firstFatal = null;
        try
        {
            await StopAllAsync().ConfigureAwait(false);
            progress?.Report(new FinderProgress(FinderPhase.Baseline, 0, 0, null, sw.Elapsed, null));

            baseline.AddRange(await RunProbesAsync(profile, options.ProbeContext, includeDns: true, cancellationToken).ConfigureAwait(false));
            _logger.LogInformation("Baseline: {Results}", string.Join(", ", baseline));
            var baselineTcp = baseline.Where(p => p.Kind != ProbeKind.Dns).ToList();
            var voice = ChooseVoice(profile, options);
            if (baselineTcp.Count > 0 && baselineTcp.All(p => p.Passed))
            {
                return Done(FinderOutcome.NoBlock, new StrategySet(null, null, voice), baselineTcp);
            }

            if (options.StopOnDnsPoison && baseline.Any(p => p.Kind == ProbeKind.Dns && p.Reason == "poisoned"))
            {
                return Done(FinderOutcome.DnsPoisoned, new StrategySet(null, null, null), baselineTcp);
            }

            var plan = options.Engines
                .Select(id => _engines.FirstOrDefault(e => e.Id == id))
                .Where(e => e is not null)
                .Select(e => (Engine: e!, Candidates: Order(catalog.For(e!.Id, StrategyProtocol.TcpTls).Where(s => s.AppliesTo(profile.Id)).ToList(), options, profile.Id)))
                .Where(x => x.Candidates.Count > 0)
                .ToList();
            var total = plan.Sum(x => x.Candidates.Count);

            CandidateReport? best = null;
            (IEngine Engine, Strategy Strategy)? bestPick = null;
            var index = 0;
            foreach (var (engine, candidates) in plan)
            {
                // A later engine is only needed when nothing passed the message tests so far.
                if (best is { AllPassed: true }) break;

                for (var i = 0; i < candidates.Count; i++)
                {
                    var candidate = candidates[i];
                    cancellationToken.ThrowIfCancellationRequested();
                    index++;
                    TimeSpan? remaining = index == 1 ? null : TimeSpan.FromTicks(sw.Elapsed.Ticks / index * (total - index + 1));
                    progress?.Report(new FinderProgress(FinderPhase.Tcp, index, total, candidate.Id, sw.Elapsed, remaining));

                    var run = new ProfileRun(profile, new StrategySet(candidate, null, null));
                    var request = new EngineRequest(engine.Id == "zapret" ? [.. options.OtherRuns.Where(r => r.Profile.Id != profile.Id), run] : [run]);
                    if (!await engine.StartAsync(request, cancellationToken).ConfigureAwait(false))
                    {
                        var error = engine.LastError;
                        if (FatalErrors.Contains(error.Kind))
                        {
                            _logger.LogWarning("Engine {Engine} cannot run ({Kind}); moving on", engine.Id, error.Kind);
                            firstFatal ??= error;
                            index += candidates.Count - i - 1;
                            break;
                        }

                        _logger.LogInformation("Candidate {Id} did not start ({Kind}); skipping", candidate.Id, error.Kind);
                        continue;
                    }

                    await Task.Delay(options.Warmup, cancellationToken).ConfigureAwait(false);
                    var context = new ProbeContext { Timeout = options.ProbeContext.Timeout, Socks5 = engine.ProxyEndpoint };
                    var results = await RunProbesAsync(profile, context, includeDns: false, cancellationToken).ConfigureAwait(false);
                    await engine.StopAsync().ConfigureAwait(false);

                    var report = new CandidateReport(candidate.Id, candidate.Cost, results, engine.Id);
                    tried.Add(report);
                    CandidateTested?.Invoke(this, report);
                    memory.Record(options.Asn, candidate.Id, report.AllPassed, profile.Id);
                    _logger.LogInformation("Candidate {Engine}/{Id}: {Results}", engine.Id, candidate.Id, string.Join(", ", results));

                    if (Better(report, best))
                    {
                        best = report;
                        bestPick = (engine, candidate);
                    }

                    if (report.AllPassed && !options.FullScan) break;
                }
            }

            if (best is null || best.PassedCount == 0 || bestPick is null)
            {
                return tried.Count == 0 && firstFatal is not null
                    ? Done(FinderOutcome.EngineFailed, new StrategySet(null, null, null), [], firstFatal)
                    : Done(FinderOutcome.NothingWorked, new StrategySet(null, null, null), [], firstFatal);
            }

            // Voice runs only on zapret; a proxy engine cannot carry Discord's UDP voice.
            var (bestEngine, bestStrategy) = bestPick.Value;
            var set = new StrategySet(bestStrategy, null, bestEngine.Id == "zapret" ? voice : null);
            return Done(best.AllPassed ? FinderOutcome.Found : FinderOutcome.Partial, set, best.Probes, firstFatal, bestEngine.Id);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation("Finder cancelled after {Count} candidates", tried.Count);
            return Done(FinderOutcome.Cancelled, new StrategySet(null, null, null), []);
        }
        finally
        {
            await StopAllAsync().ConfigureAwait(false);
        }

        FinderResult Done(FinderOutcome outcome, StrategySet set, IReadOnlyList<ProbeResult> results, EngineError? error = null, string? engineId = null)
        {
            progress?.Report(new FinderProgress(FinderPhase.Done, tried.Count, tried.Count, set.Tcp?.Id, sw.Elapsed, TimeSpan.Zero));
            _logger.LogInformation("Finder finished: {Outcome} {Engine} [{Ids}] in {Elapsed}", outcome, engineId ?? "-", string.Join(", ", set.Ids), sw.Elapsed);
            return new FinderResult(outcome, set, results, baseline, tried, sw.Elapsed, error, engineId);
        }
    }

    private async Task StopAllAsync()
    {
        foreach (var e in _engines) await e.StopAsync().ConfigureAwait(false);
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
    internal IReadOnlyList<Strategy> Order(IReadOnlyList<Strategy> strategies, FinderOptions options, string profileId = StrategyMemory.LegacyProfile)
    {
        if (options.FullScan) return strategies.OrderBy(s => s.Cost).ThenBy(s => s.Id, StringComparer.Ordinal).ToList();

        return strategies
            .Select(s => (s, m: memory.Get(options.Asn, s.Id, profileId)))
            .OrderByDescending(x => x.m is { Successes: > 0, LastPassed: true })
            .ThenByDescending(x => options.PreferredStrategyIds.Contains(x.s.Id))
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
        var list = catalog.For("zapret", StrategyProtocol.UdpVoice).Where(s => s.AppliesTo(profile.Id)).ToList();
        var confirmed = list.FirstOrDefault(s => memory.Get(options.Asn, s.Id, profile.Id)?.UserConfirmed == true && s.Id != skip);
        if (confirmed is not null) return confirmed;
        var afterSkip = skip is null ? list : list.SkipWhile(s => s.Id != skip).Skip(1).ToList();
        return afterSkip.FirstOrDefault(s => memory.Get(options.Asn, s.Id, profile.Id)?.UserConfirmed != false) ?? list.FirstOrDefault();
    }

    private async Task<IReadOnlyList<ProbeResult>> RunProbesAsync(Profile profile, ProbeContext context, bool includeDns, CancellationToken ct)
    {
        var selected = _probes.Where(p => p.AppliesTo(profile) && p.Kind != ProbeKind.Voice && (includeDns || p.Kind != ProbeKind.Dns));
        return await Task.WhenAll(selected.Select(p => p.RunAsync(profile, context, ct))).ConfigureAwait(false);
    }

    private static bool Better(CandidateReport report, CandidateReport? best) =>
        best is null || report.PassedCount > best.PassedCount || (report.PassedCount == best.PassedCount && report.Cost < best.Cost && !best.AllPassed);
}

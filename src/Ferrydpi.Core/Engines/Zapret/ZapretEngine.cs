using Ferrydpi.Core.Platform;
using Ferrydpi.Core.Profiles;
using Microsoft.Extensions.Logging;

namespace Ferrydpi.Core.Engines.Zapret;

/// <summary>winws (zapret) with the WinDivert driver. Requires administrator rights.</summary>
public sealed class ZapretEngine : ProcessEngine
{
    public const string EngineId = "zapret";
    private const string Executable = "zapret/winws.exe";

    private readonly EngineIntegrity _integrity;
    private readonly HostlistWriter _hostlists;
    private readonly ConflictDetector _conflicts;
    private readonly Func<bool> _isElevated;

    public ZapretEngine(
        EngineIntegrity integrity,
        HostlistWriter hostlists,
        ConflictDetector conflicts,
        IEngineProcessFactory factory,
        ILogger<ZapretEngine> logger,
        EngineOptions? options = null,
        Func<bool>? isElevated = null)
        : base(factory, logger, options)
    {
        _integrity = integrity;
        _hostlists = hostlists;
        _conflicts = conflicts;
        _isElevated = isElevated ?? (() => Elevation.IsElevated);
    }

    public override string Id => EngineId;

    /// <summary>Conflicts found by the last start attempt (UI shows names and advice).</summary>
    public IReadOnlyList<Conflict> LastConflicts { get; private set; } = [];

    protected override Task<EngineLaunch> PrepareAsync(EngineRequest request, CancellationToken cancellationToken)
    {
        if (!_isElevated())
        {
            throw new EnginePreparationException(new EngineError(EngineErrorKind.NotElevated, "winws needs administrator rights"));
        }

        var integrity = _integrity.Verify(EngineId);
        if (!integrity.IsOk)
        {
            var detail = string.Join(", ", integrity.Issues.Select(i => $"{i.RelativePath}: {i.Problem}"));
            throw new EnginePreparationException(new EngineError(EngineErrorKind.IntegrityFailed, detail));
        }

        var own = ProcessId is { } pid ? new HashSet<int> { pid } : new HashSet<int>();
        LastConflicts = _conflicts.Detect(own);
        foreach (var c in LastConflicts.Where(c => !c.Blocks))
        {
            Logger.LogWarning("Possible interference from {Process} ({Kind})", c.ProcessName, c.Kind);
        }

        var blocking = LastConflicts.Where(c => c.Blocks).ToList();
        if (blocking.Count > 0)
        {
            throw new EnginePreparationException(new EngineError(
                EngineErrorKind.ConflictDetected, string.Join(", ", blocking.Select(c => $"{c.ProcessName} ({c.ProcessId})"))));
        }

        IReadOnlyList<string> args;
        try
        {
            args = WinwsArgumentBuilder.Build(request, _hostlists.Write);
        }
        catch (StrategyValidationException ex)
        {
            throw new EnginePreparationException(new EngineError(EngineErrorKind.InvalidArguments, ex.Message));
        }

        var exe = _integrity.PathOf(Executable);
        return Task.FromResult(new EngineLaunch(exe, args, Path.GetDirectoryName(exe)!));
    }
}

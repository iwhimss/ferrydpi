using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Strategies;

namespace Ferrydpi.Core.Engines;

public enum EngineState { Stopped, Starting, Running, Stopping, Faulted }

public enum EngineErrorKind
{
    None,
    IntegrityFailed,
    ConflictDetected,
    NotElevated,
    DriverLoadFailed,
    AccessDenied,
    FileNotFound,
    InvalidArguments,
    ExitedEarly,
    CrashedRepeatedly,
    PortUnavailable,
    Unknown,
}

public sealed record EngineError(EngineErrorKind Kind, string Detail)
{
    public static readonly EngineError None = new(EngineErrorKind.None, string.Empty);
}

/// <summary>What to run: each enabled profile with its strategies.</summary>
public sealed record EngineRequest(IReadOnlyList<ProfileRun> Profiles)
{
    public string Describe() => string.Join("; ", Profiles.Select(p => $"{p.Profile.Id}=[{string.Join(", ", p.Strategies.Ids)}]"));
}

public sealed record ProfileRun(Profile Profile, StrategySet Strategies);

public sealed class EngineStateChangedEventArgs(EngineState state, EngineError error) : EventArgs
{
    public EngineState State { get; } = state;
    public EngineError Error { get; } = error;
}

public interface IEngine : IAsyncDisposable
{
    string Id { get; }

    EngineState State { get; }

    EngineError LastError { get; }

    EngineRequest? CurrentRequest { get; }

    event EventHandler<EngineStateChangedEventArgs>? StateChanged;

    /// <summary>Starts (or restarts with a new request). Returns false when the engine ends up faulted.</summary>
    Task<bool> StartAsync(EngineRequest request, CancellationToken cancellationToken = default);

    Task StopAsync();

    /// <summary>Local proxy the engine serves while running (ByeDPI); null for engines that work on all traffic.</summary>
    System.Net.IPEndPoint? ProxyEndpoint => null;

    /// <summary>Executable name and arguments of the running process (advanced view); null when not running.</summary>
    IReadOnlyList<string>? CommandLine => null;
}

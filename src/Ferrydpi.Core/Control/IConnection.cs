using Ferrydpi.Core.Dns;
using Ferrydpi.Core.Finder;
using Ferrydpi.Core.Settings;

namespace Ferrydpi.Core.Control;

/// <summary>
/// What the UI needs from a connection. Implemented in-process by <see cref="ConnectionController"/>
/// and, when the Windows service is installed, by the IPC client that forwards to the service's controller.
/// The UI does not know which one it talks to.
/// </summary>
public interface IConnection
{
    event EventHandler<CandidateReport>? CandidateTested;

    event EventHandler<ConnectionStatus>? StatusChanged;

    event EventHandler<FinderProgress>? FinderProgressChanged;

    event EventHandler<FinderResult>? FinderCompleted;

    /// <summary>"local" (engine runs inside the app) or "service".</summary>
    string Host { get; }

    ConnectionStatus Status { get; }

    FinderResult? LastFinderResult { get; }

    bool IsSearching { get; }

    bool HasSavedStrategy { get; }

    EngineMode Mode { get; }

    string PrimaryProfileId { get; }

    /// <summary>Start with the saved strategy (quick-verified), or search first when there is none.</summary>
    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync();

    Task<FinderResult?> SearchAsync(bool fullScan, CancellationToken cancellationToken = default);

    Task StartVoiceOnlyAsync();

    /// <summary>Runs the finder for one profile; the other enabled profiles keep their strategies.</summary>
    Task<FinderResult?> SearchProfileAsync(string profileId, bool fullScan);

    /// <summary>Searches every enabled profile in turn, trying what already worked for an earlier one first.</summary>
    Task SearchAllAsync(bool fullScan);

    /// <summary>The enabled profiles changed (settings): restart the engine with the new set if it is running.</summary>
    Task ApplyProfilesAsync();

    void CancelSearch();

    Task ConfirmVoiceAsync(bool works);

    void ForgetSaved();

    void SetMode(EngineMode mode);

    /// <summary>DNS protection state (owned by whichever process runs the engine).</summary>
    DnsStatus Dns { get; }

    /// <summary>Saves the choice and turns protection on (provider) or off (everything restored).</summary>
    Task SetDnsProtectionAsync(bool enabled, string providerId);

    /// <summary>Advanced mode: run once with edited arguments for one protocol; nothing is saved.</summary>
    /// <summary>Advanced mode: keep the last passing trial as the user's own strategy. Returns its id.</summary>
    Task<string?> SaveTrialAsync(string? name);

    Task<bool> RemoveUserStrategyAsync(string id);

    /// <summary>Imports a .ferrystrategy document; returns how many strategies were added.</summary>
    Task<int> ImportUserStrategiesAsync(string json);

    Task<bool> TryStrategyAsync(Strategies.StrategyProtocol protocol, IReadOnlyList<string> args, CancellationToken cancellationToken = default);
}

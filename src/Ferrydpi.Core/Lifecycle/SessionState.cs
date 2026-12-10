using Ferrydpi.Core.Common;

namespace Ferrydpi.Core.Lifecycle;

/// <summary>What the previous run left behind. Stored in state/session.json.</summary>
public sealed class SessionState
{
    public bool EngineRunning { get; set; }

    public int? EnginePid { get; set; }

    public DateTimeOffset? EngineStartedAt { get; set; }

    /// <summary>False from launch until a normal exit; still false after a crash or power loss.</summary>
    public bool CleanExit { get; set; } = true;
}

/// <summary>
/// Keeps <see cref="SessionState"/> on disk. <see cref="MarkLaunched"/> captures the previous run
/// and flags this one as running, so a crash is visible at the next start.
/// </summary>
public sealed class SessionStateStore(string path)
{
    private readonly object _gate = new();
    private SessionState _state = new();

    /// <summary>The state the previous run left, as read by <see cref="MarkLaunched"/>.</summary>
    public SessionState Previous { get; private set; } = new();

    public SessionState MarkLaunched()
    {
        lock (_gate)
        {
            Previous = Read() ?? new SessionState();
            _state = new SessionState { CleanExit = false };
            Save();
            return Previous;
        }
    }

    public void EngineStarted(int? pid)
    {
        lock (_gate)
        {
            _state.EngineRunning = true;
            _state.EnginePid = pid;
            _state.EngineStartedAt = DateTimeOffset.Now;
            Save();
        }
    }

    public void EngineStopped()
    {
        lock (_gate)
        {
            if (!_state.EngineRunning) return;
            _state.EngineRunning = false;
            _state.EnginePid = null;
            _state.EngineStartedAt = null;
            Save();
        }
    }

    public void MarkCleanExit()
    {
        lock (_gate)
        {
            _state.EngineRunning = false;
            _state.EnginePid = null;
            _state.EngineStartedAt = null;
            _state.CleanExit = true;
            Save();
        }
    }

    private SessionState? Read()
    {
        try
        {
            return File.Exists(path) ? AtomicFile.ReadJson<SessionState>(path) : null;
        }
        catch (Exception)
        {
            // A torn or garbled file means the last run did not finish cleanly.
            return new SessionState { CleanExit = false };
        }
    }

    private void Save()
    {
        try
        {
            AtomicFile.WriteJson(path, _state);
        }
        catch (IOException)
        {
            // Losing one update only weakens crash detection; never fail the caller.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

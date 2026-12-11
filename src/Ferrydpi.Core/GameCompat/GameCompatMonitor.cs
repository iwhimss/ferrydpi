using System.Diagnostics;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.GameCompat;

/// <summary>What the game-mode side of the controller must do; implemented by <see cref="ConnectionController"/>.</summary>
public interface IGameModeTarget
{
    Task EnterGameModeAsync(GameAction action, string name);

    Task ExitGameModeAsync();
}

/// <summary>
/// Watches for anti-cheat processes in the process that owns the engine (service, or the elevated app). A light
/// poll every 3 s (no WMI dependency) meets the "within 5 s" goal. The game mode ends 10 s after the last one closes,
/// so a launcher restarting the anti-cheat does not flip the engine back and forth.
/// </summary>
public sealed class GameCompatMonitor : IDisposable
{
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan ExitDelay = TimeSpan.FromSeconds(10);

    private readonly IGameModeTarget _target;
    private readonly SettingsStore _settings;
    private readonly Func<IEnumerable<string>> _processNames;
    private readonly Func<DateTimeOffset> _now;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Timer? _timer;
    private DateTimeOffset? _lastSeen;

    public GameCompatMonitor(IGameModeTarget target, SettingsStore settings, ILogger<GameCompatMonitor>? logger = null,
        Func<IEnumerable<string>>? processNames = null, Func<DateTimeOffset>? clock = null)
    {
        _target = target;
        _settings = settings;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        _processNames = processNames ?? ListProcessNames;
        _now = clock ?? (() => DateTimeOffset.UtcNow);
    }

    /// <summary>Name of the anti-cheat that started game mode; null when not in game mode.</summary>
    public string? Active { get; private set; }

    public void Start() => _timer ??= new Timer(_ => _ = TickAsync(), null, TimeSpan.FromSeconds(2), PollInterval);

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
    }

    /// <summary>One poll; public for tests.</summary>
    public async Task TickAsync()
    {
        if (!await _gate.WaitAsync(0).ConfigureAwait(false)) return; // previous tick still switching engines
        try
        {
            var s = _settings.Current;
            var running = s.GameCompatEnabled ? AntiCheatCatalog.Running(_processNames(), s.CustomGameProcesses) : [];
            if (running.Count > 0)
            {
                _lastSeen = _now();
                if (Active is null)
                {
                    Active = running[0].Name;
                    _logger.LogInformation("Anti-cheat started: {Name}; game mode {Action}", Active, s.GameAction);
                    await _target.EnterGameModeAsync(s.GameAction, Active).ConfigureAwait(false);
                }

                return;
            }

            if (Active is not null && (!s.GameCompatEnabled || _lastSeen is null || _now() - _lastSeen >= ExitDelay))
            {
                _logger.LogInformation("Anti-cheat closed: {Name}; leaving game mode", Active);
                Active = null;
                await _target.ExitGameModeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            _logger.LogWarning(ex, "Game compatibility check failed");
        }
        finally
        {
            _gate.Release();
        }
    }

    private static IEnumerable<string> ListProcessNames()
    {
        var processes = Process.GetProcesses();
        try
        {
            return processes.Select(p => p.ProcessName).ToList();
        }
        finally
        {
            foreach (var p in processes) p.Dispose();
        }
    }
}

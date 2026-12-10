using System.Diagnostics;
using Ferrydpi.Core.Platform;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Lifecycle;

public sealed record RecoveryReport(
    bool PreviousRunWasUnclean,
    IReadOnlyList<int> StoppedOrphans,
    IReadOnlyList<int> UnstoppableOrphans,
    bool DriverLeftRunning)
{
    /// <summary>True when the user should hear about it: we cleaned something up or need their help.</summary>
    public bool NeedsAttention => StoppedOrphans.Count > 0 || UnstoppableOrphans.Count > 0 || DriverLeftRunning;
}

/// <summary>
/// Runs once at launch. Stops winws processes started from our own engines folder that outlived
/// their Ferrydpi (normally the job object prevents this), and spots a WinDivert driver that is
/// still loaded with nobody using it. It never touches other programs and never removes the driver
/// by itself; that needs the user's consent.
/// </summary>
public sealed class StartupRecovery
{
    private readonly string _enginesDirectory;
    private readonly Func<IEnumerable<RunningProcess>> _processes;
    private readonly Func<int, bool> _stop;
    private readonly Func<DriverState> _driverState;
    private readonly ILogger _logger;

    public StartupRecovery(
        string enginesDirectory,
        Func<DriverState> driverState,
        ILogger<StartupRecovery>? logger = null,
        Func<IEnumerable<RunningProcess>>? processes = null,
        Func<int, bool>? stop = null)
    {
        _enginesDirectory = Path.GetFullPath(enginesDirectory).TrimEnd('\\') + "\\";
        _driverState = driverState;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        _processes = processes ?? ProcessList.Snapshot;
        _stop = stop ?? StopProcess;
    }

    public RecoveryReport Run(SessionState previous)
    {
        var unclean = !previous.CleanExit;
        var stopped = new List<int>();
        var unstoppable = new List<int>();
        var processes = _processes().ToList();

        foreach (var p in processes.Where(IsWinws))
        {
            var ours = p.ImagePath is not null
                ? p.ImagePath.StartsWith(_enginesDirectory, StringComparison.OrdinalIgnoreCase)
                : unclean && previous.EnginePid == p.Pid; // Path hidden (higher integrity): trust our own record only.
            if (!ours) continue;

            if (_stop(p.Pid)) stopped.Add(p.Pid);
            else unstoppable.Add(p.Pid);
        }

        // Another WinDivert user (GoodbyeDPI, a foreign winws...) legitimately keeps the driver loaded.
        var otherUsers = processes.Any(p => !stopped.Contains(p.Pid) && (IsWinws(p) || ConflictDetector.IsDpiToolName(p.Name)));
        var driverLeft = unclean && !otherUsers && SafeDriverState() == DriverState.Running;

        var report = new RecoveryReport(unclean, stopped, unstoppable, driverLeft);
        if (unclean || report.NeedsAttention)
        {
            _logger.LogWarning(
                "Startup recovery: previous run unclean={Unclean}, stopped orphans={Stopped}, could not stop={Unstoppable}, driver left running={Driver}",
                unclean, stopped.Count, unstoppable.Count, driverLeft);
        }

        return report;
    }

    private static bool IsWinws(RunningProcess p) => p.Name.Equals("winws", StringComparison.OrdinalIgnoreCase);

    private DriverState SafeDriverState()
    {
        try
        {
            return _driverState();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Driver state query failed");
            return DriverState.Unknown;
        }
    }

    private bool StopProcess(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            p.Kill();
            return p.WaitForExit(3000);
        }
        catch (ArgumentException)
        {
            return true; // Already gone.
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _logger.LogWarning(ex, "Could not stop orphan engine process {Pid}", pid);
            return false;
        }
    }
}

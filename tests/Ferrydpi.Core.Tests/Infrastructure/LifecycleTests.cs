using Ferrydpi.Core.Lifecycle;
using Ferrydpi.Core.Platform;
using Xunit;

namespace Ferrydpi.Core.Tests.Infrastructure;

public sealed class LifecycleTests
{
    private const string Engines = @"C:\Program Files\Ferrydpi\engines";

    [Fact]
    public void Session_detects_unclean_previous_run()
    {
        using var dir = new TempDir();
        var path = dir.File("session.json");

        var first = new SessionStateStore(path);
        Assert.True(first.MarkLaunched().CleanExit); // Nothing on disk: treated as clean.
        first.EngineStarted(42);

        // Crash: no MarkCleanExit.
        var second = new SessionStateStore(path);
        var previous = second.MarkLaunched();
        Assert.False(previous.CleanExit);
        Assert.True(previous.EngineRunning);
        Assert.Equal(42, previous.EnginePid);

        second.MarkCleanExit();
        Assert.True(new SessionStateStore(path).MarkLaunched().CleanExit);
    }

    [Fact]
    public void Recovery_stops_only_our_winws()
    {
        var stopped = new List<int>();
        var processes = new[]
        {
            new RunningProcess(10, "winws", Engines + @"\zapret\winws.exe"),
            new RunningProcess(11, "winws", @"C:\zapret\winws.exe"),
            new RunningProcess(12, "notepad", @"C:\Windows\notepad.exe"),
        };
        var recovery = new StartupRecovery(Engines, () => DriverState.Running, processes: () => processes, stop: pid => { stopped.Add(pid); return true; });

        var report = recovery.Run(new SessionState { CleanExit = false });

        Assert.Equal([10], stopped);
        Assert.Equal([10], report.StoppedOrphans);
        Assert.False(report.DriverLeftRunning); // The foreign winws still uses the driver.
        Assert.True(report.NeedsAttention);
    }

    [Fact]
    public void Recovery_trusts_recorded_pid_when_path_is_hidden()
    {
        var processes = new[] { new RunningProcess(20, "winws", null), new RunningProcess(21, "winws", null) };
        var recovery = new StartupRecovery(Engines, () => DriverState.Stopped, processes: () => processes, stop: _ => false);

        var report = recovery.Run(new SessionState { CleanExit = false, EnginePid = 20 });

        Assert.Equal([20], report.UnstoppableOrphans);
        Assert.Empty(report.StoppedOrphans);
    }

    [Fact]
    public void Recovery_reports_driver_left_after_crash_only()
    {
        var recovery = new StartupRecovery(Engines, () => DriverState.Running, processes: () => [], stop: _ => true);

        Assert.True(recovery.Run(new SessionState { CleanExit = false }).DriverLeftRunning);
        Assert.False(recovery.Run(new SessionState { CleanExit = true }).NeedsAttention);
    }

    [Fact]
    public void Recovery_leaves_driver_to_other_dpi_tools()
    {
        var processes = new[] { new RunningProcess(30, "goodbyedpi", @"C:\gdpi\goodbyedpi.exe") };
        var recovery = new StartupRecovery(Engines, () => DriverState.Running, processes: () => processes, stop: _ => true);

        Assert.False(recovery.Run(new SessionState { CleanExit = false }).DriverLeftRunning);
    }
}

using Ferrydpi.Core.Changes;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Engines.Zapret;
using Ferrydpi.Core.Ipc;
using Ferrydpi.Core.Lifecycle;
using Ferrydpi.Core.Paths;
using Ferrydpi.Core.Platform;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Strategies;

namespace Ferrydpi.Service;

/// <summary>
/// Owns the engine while the service is installed: starts the saved strategy at boot, serves the UI over the
/// control pipe, and records the driver in the change ledger. The UI never starts an engine itself in this mode.
/// </summary>
public sealed class FerrydpiWorker(
    ConnectionController controller,
    Ferrydpi.Core.GameCompat.GameCompatMonitor gameCompat,
    ZapretEngine zapret,
    SettingsStore settings,
    ChangeLedger ledger,
    WinDivertService driver,
    RemoteStrategySource strategies,
    AppPaths paths,
    ILogger<FerrydpiWorker> logger,
    ILogger<IpcServer> ipcLogger,
    ILogger<StartupRecovery> recoveryLogger) : BackgroundService
{
    public const string ServiceName = "FerrydpiService";

    private IpcServer? _server;
    private SessionStateStore? _session;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Ferrydpi service {Version} starting from the install folder", GetType().Assembly.GetName().Version?.ToString(3));
        settings.StartWatching();

        // Own session file: the app keeps its own, and only one of them runs an engine.
        _session = new SessionStateStore(paths.State("service-session.json"));
        var previous = _session.MarkLaunched();
        var report = new StartupRecovery(paths.EnginesDirectory, driver.Overall, recoveryLogger).Run(previous);
        if (report.NeedsAttention) logger.LogWarning("Recovered after an unclean stop: {Report}", report);
        await ledger.RecoverInterruptedAsync(stoppingToken);

        zapret.StateChanged += (_, e) =>
        {
            if (e.State == EngineState.Running)
            {
                _session.EngineStarted((zapret as ProcessEngine)?.ProcessId);
                ledger.Observe(new DriverChange(driver));
            }
            else if (e.State is EngineState.Stopped or EngineState.Faulted)
            {
                _session.EngineStopped();
            }
        };

        strategies.Start();
        _server = new IpcServer(controller, image => PipeIdentity.IsOurBinary(image, paths.AppDirectory, PipeIdentity.AppExe),
            PipeIdentity.ControlPipe, PipeIdentity.ServiceOnly(), ipcLogger);
        _server.Start();

        // Leftover DNS changes (crash, power loss) are undone before anything else; then protection resumes if on.
        await controller.InitializeDnsAsync();
        gameCompat.Start();

        // Unattended: only a strategy found earlier is started; searching waits for the user.
        if (controller.HasSavedStrategy)
        {
            logger.LogInformation("Starting the saved strategy");
            await controller.StartAsync(stoppingToken);
        }

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Ferrydpi service stopping");
        await controller.StopAsync();
        await controller.ShutdownDnsAsync();
        if (_server is not null) await _server.DisposeAsync();
        _session?.MarkCleanExit();
        await base.StopAsync(cancellationToken);
    }
}

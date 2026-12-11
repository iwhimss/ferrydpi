using System.ComponentModel;
using System.Windows;
using Ferrydpi.App.Localization;
using Ferrydpi.App.Tray;
using Ferrydpi.App.ViewModels;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Engines.Zapret;
using Ferrydpi.Core.Changes;
using Ferrydpi.Core.Platform;
using Ferrydpi.Core.Lifecycle;
using Ferrydpi.Core.Network;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Strategies;
using Microsoft.Extensions.Logging;

namespace Ferrydpi.App.Services;

/// <summary>
/// Window close behaviour, tray menu actions, clean exit bookkeeping, crash recovery at launch,
/// and the few notifications worth interrupting the user for.
/// </summary>
public sealed class LifecycleService(
    ShellWindow window,
    ShellViewModel shell,
    IConnection controller,
    ZapretEngine engine,
    SettingsStore settings,
    SessionStateStore session,
    StartupRecovery recovery,
    DialogService dialogs,
    AppActions actions,
    StrategyCatalog catalog,
    ChangeLedger ledger,
    WinDivertService driver,
    Ferrydpi.Core.Updates.UpdateChecker updates,
    Ferrydpi.Core.GameCompat.GameCompatMonitor gameCompat,
    ILogger<LifecycleService> logger) : IDisposable
{
    private TrayIconService? _tray;
    private bool _exiting;
    private ConnectionStatus _lastStatus = ConnectionStatus.Stopped;
    private string? _lastAsn;

    public void Start()
    {
        var previous = session.MarkLaunched();
        engine.StateChanged += OnEngineStateChanged;
        Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
        Microsoft.Win32.SystemEvents.SessionSwitch += OnSessionSwitch;

        _tray = new TrayIconService(controller, shell);
        _tray.OpenRequested += (_, _) =>
        {
            window.BringToFront();
            if (_updateNoticePending) shell.Navigate(Page.About);
            _updateNoticePending = false;
            if (_healthNoticePending && controller.Status.Health?.State == Ferrydpi.Core.Health.HealthState.Broken && !controller.IsSearching)
            {
                shell.Navigate(Page.Finder);
                _ = controller.SearchAsync(fullScan: false);
            }

            _healthNoticePending = false;
        };
        _tray.SearchRequested += (_, _) =>
        {
            window.BringToFront();
            shell.Navigate(Page.Finder);
            if (!controller.IsSearching) _ = controller.SearchAsync(fullScan: false);
        };
        _tray.ExitRequested += (_, _) => Exit();

        window.CloseRequested += OnCloseRequested;
        controller.StatusChanged += (_, s) => HomeViewModel.OnUi(() => OnStatus(s));
        shell.Home.OperatorResolved += (_, info) => OnOperator(info);
        catalog.Changed += (_, _) => HomeViewModel.OnUi(OnCatalogChanged);
        updates.Changed += (_, r) => HomeViewModel.OnUi(() => OnUpdate(r));
        Application.Current.SessionEnding += (_, e) =>
        {
            logger.LogInformation("Windows session ending ({Reason}); stopping the engine", e.ReasonSessionEnding);
            StopEngineForExit();
        };

        // The service recovers its own engine; recovering here would stop the service's winws.
        if (controller.Host == "local") _ = RecoverAsync(previous);
        if (controller is ConnectionController local)
        {
            _ = Task.Run(local.InitializeDnsAsync);
            gameCompat.Start();
        }
        _ = Task.Run(async () =>
        {
            await ledger.RecoverInterruptedAsync();
            ledger.Prune();
        });
    }

    /// <summary>Real exit: from the tray menu, or the close button when the setting says so.</summary>
    public void Exit()
    {
        _exiting = true;
        Application.Current.Shutdown(0);
    }

    /// <summary>Called from App.OnExit after everything else has stopped.</summary>
    public void MarkCleanExit() => session.MarkCleanExit();

    public void Dispose()
    {
        engine.StateChanged -= OnEngineStateChanged;
        _tray?.Dispose();
    }

    private void StopEngineForExit()
    {
        if (controller.Host != "local") return; // The service keeps the connection after sign-out.
        try
        {
            controller.StopAsync().Wait(TimeSpan.FromSeconds(3));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Stopping the engine at exit failed");
        }

        // The loopback forwarder lives in this process: DNS must go back before it exits, or the internet stops.
        try
        {
            if (controller is ConnectionController local) local.ShutdownDnsAsync().Wait(TimeSpan.FromSeconds(10));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Stopping the engine at exit failed");
        }
    }

    private void OnCloseRequested(object? sender, CancelEventArgs e)
    {
        if (_exiting) return;
        if (settings.Current.CloseBehavior == CloseBehavior.Exit)
        {
            Exit();
            return;
        }

        e.Cancel = true;
        window.Hide();
        if (!settings.Current.CloseToTrayNoticeShown)
        {
            settings.Update(s => s.CloseToTrayNoticeShown = true);
            _tray?.Notify(Loc.Get("Tray_Notice_Title"), Loc.Get("Tray_Notice_Body"));
        }
    }

    private void OnEngineStateChanged(object? sender, EngineStateChangedEventArgs e)
    {
        switch (e.State)
        {
            case EngineState.Running:
                session.EngineStarted((engine as ProcessEngine)?.ProcessId);
                ledger.Observe(new DriverChange(driver));
                break;
            case EngineState.Stopped or EngineState.Faulted:
                session.EngineStopped();
                break;
        }
    }

    private void OnStatus(ConnectionStatus status)
    {
        var previous = _lastStatus;
        _lastStatus = status;
        if (status.GameMode != previous.GameMode)
        {
            var action = settings.Current.GameAction;
            if (status.GameMode is { } game) NotifyIfAway(Loc.Format("Notify_Game_Title", game), Loc.Get("Notify_Game_" + action), isError: false);
            else if (previous.GameMode is { } closed) NotifyIfAway(Loc.Format("Notify_GameEnd_Title", closed), Loc.Get("Notify_GameEnd_Body"), isError: false);
            return;
        }
        if (status.Health?.State == Ferrydpi.Core.Health.HealthState.Broken && previous.Health?.State != Ferrydpi.Core.Health.HealthState.Broken)
        {
            _healthNoticePending = settings.Current.ShowNotifications;
            NotifyIfAway(Loc.Get("Notify_Broken_Title"), Loc.Get("Notify_Broken_Body"), isError: true);
            return;
        }

        if (status.State != ConnectionState.Error || previous.State == ConnectionState.Error) return;

        // Only failures the user would otherwise miss; the home screen already explains them.
        var title = previous.State == ConnectionState.Connected ? Loc.Get("Notify_Lost_Title")
            : status.Problem == ConnectionProblem.StrategyStale ? Loc.Get("Notify_Stale_Title")
            : Loc.Get("Notify_Error_Title");
        NotifyIfAway(title, shell.Home.Detail, isError: true);
    }

    private void OnOperator(AsnInfo? info)
    {
        if (info is null) return;
        var changed = _lastAsn is not null && _lastAsn != info.Asn;
        _lastAsn = info.Asn;
        if (!changed) return;

        var savedFor = settings.Current.SelectedStrategies.TryGetValue(controller.PrimaryProfileId, out var saved) ? saved.Asn : null;
        if (savedFor is not null && savedFor != info.Asn)
        {
            logger.LogInformation("Network changed to another operator; the saved strategy was found on a different one");
            NotifyIfAway(Loc.Get("Notify_Operator_Title"), Loc.Format("Notify_Operator_Body", info.DisplayName), isError: false);
        }
    }

    /// <summary>A newer list may drop or deprecate the saved strategy; then the next Start searches again.</summary>
    private void OnCatalogChanged()
    {
        if (!settings.Current.SelectedStrategies.TryGetValue(controller.PrimaryProfileId, out var saved)) return;
        var gone = saved.StrategyIds.Where(id => catalog.Find(id) is not { Deprecated: false }).ToList();
        if (gone.Count == 0) return;

        logger.LogInformation("Strategy list v{Version} no longer offers saved strategies {Ids}", catalog.ListVersion, gone);
        NotifyIfAway(Loc.Get("Notify_ListChanged_Title"), Loc.Get("Notify_ListChanged_Body"), isError: false);
    }

    private string? _notifiedVersion;
    private bool _updateNoticePending;
    private bool _healthNoticePending;

    // Wake-up and unlock: one health check soon (local engine only; the service sees network changes itself).
    private void OnPowerModeChanged(object? sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        if (e.Mode == Microsoft.Win32.PowerModes.Resume && controller is ConnectionController local) local.TriggerHealthCheck();
    }

    private void OnSessionSwitch(object? sender, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock && controller is ConnectionController local) local.TriggerHealthCheck();
    }

    private void OnUpdate(Ferrydpi.Core.Updates.UpdateCheckResult? result)
    {
        if (result is not { Outcome: Ferrydpi.Core.Updates.UpdateCheckOutcome.Available, Manifest: { } m } || _notifiedVersion == m.Version) return;
        _notifiedVersion = m.Version;
        _updateNoticePending = settings.Current.ShowNotifications && !(window.IsVisible && window.IsActive);
        NotifyIfAway(Loc.Format("Notify_Update_Title", m.Version), Loc.Get("Notify_Update_Body"), isError: false);
    }

    private void NotifyIfAway(string title, string body, bool isError)
    {
        if (!settings.Current.ShowNotifications) return;
        if (window.IsVisible && window.IsActive && window.WindowState != WindowState.Minimized) return;
        _tray?.Notify(title, body, isError);
    }

    private async Task RecoverAsync(SessionState previous)
    {
        RecoveryReport report;
        try
        {
            report = await Task.Run(() => recovery.Run(previous));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Startup recovery failed");
            return;
        }

        if (!report.NeedsAttention) return;

        var lines = new List<string>();
        if (report.StoppedOrphans.Count > 0) lines.Add(Loc.Get("Recovery_Stopped"));
        if (report.UnstoppableOrphans.Count > 0) lines.Add(Loc.Get("Recovery_Unstoppable"));
        if (report.DriverLeftRunning) lines.Add(Loc.Get("Recovery_Driver"));

        var needsElevation = report.UnstoppableOrphans.Count > 0 && !Elevation.IsElevated;
        var offerClean = report.DriverLeftRunning && !needsElevation;
        var ok = await dialogs.ShowAsync(new DialogRequest
        {
            Title = Loc.Get("Recovery_Title"),
            Body = string.Join("\n\n", lines),
            ConfirmText = needsElevation ? Loc.Get("Elevation_Restart") : offerClean ? Loc.Get("Driver_Clean_Confirm") : Loc.Get("Common_Ok"),
            CancelText = needsElevation || offerClean ? Loc.Get("FirstRun_Later") : null,
        });
        if (!ok) return;
        if (needsElevation) await actions.RestartElevatedAsync(confirmed: true);
        else if (offerClean) await actions.CleanDriverAsync(confirmed: true);
    }
}

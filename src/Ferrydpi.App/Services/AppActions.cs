using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using Ferrydpi.App.Localization;
using Ferrydpi.Core.Common;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Diagnostics;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Engines.Zapret;
using Ferrydpi.Core.Network;
using Ferrydpi.Core.Paths;
using Ferrydpi.Core.Platform;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Strategies;
using Ferrydpi.Core.Apps;
using Ferrydpi.Core.Changes;
using Ferrydpi.Core.Lifecycle;
using System.Security.Principal;
using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace Ferrydpi.App.Services;

/// <summary>Actions reachable from several screens (error buttons, settings, tray).</summary>
public sealed class AppActions(
    DialogService dialogs,
    IConnection controller,
    WinDivertService driver,
    DiagnosticReportBuilder reports,
    EngineIntegrity integrity,
    StrategyCatalog catalog,
    DiscordLauncher discord,
    ChangeLedger ledger,
    Ferrydpi.Core.Maintenance.SystemMaintenance maintenance,
    ConflictDetector conflicts,
    AsnResolver asn,
    SettingsStore settings,
    AppPaths paths,
    ILogger<AppActions> logger,
    Ferrydpi.Core.Health.HealthHistory healthHistory)
{
    public const string RepositoryUrl = "https://github.com/iwhimss/ferrydpi";

    public static string Version => typeof(AppActions).Assembly.GetName().Version?.ToString(3) ?? "?";

    public async Task RestartElevatedAsync(bool confirmed = false)
    {
        var ok = confirmed || await dialogs.ShowAsync(new DialogRequest
        {
            Title = Loc.Get("Elevation_Title"),
            Body = Loc.Get("Elevation_Body"),
            ConfirmText = Loc.Get("Elevation_Restart"),
            CancelText = Loc.Get("Common_Cancel"),
        });
        if (!ok) return;
        await controller.StopAsync();
        if (Elevation.TryRestartElevated()) Application.Current.Shutdown(0);
    }

    /// <summary>Stops our engine, then removes the WinDivert service after explicit consent.</summary>
    /// <param name="confirmed">The caller already showed a dialog that explained the cleanup and got consent.</param>
    public async Task CleanDriverAsync(bool confirmed = false)
    {
        var others = conflicts.Detect(new HashSet<int>()).Where(c => c.Blocks).Select(c => c.ProcessName).Distinct().ToList();
        var body = Loc.Get("Driver_Clean_Body");
        if (others.Count > 0) body += "\n\n" + Loc.Format("Driver_Clean_InUse", string.Join(", ", others));

        var ok = confirmed || await dialogs.ShowAsync(new DialogRequest
        {
            Title = Loc.Get("Driver_Clean_Title"),
            Body = body,
            ConfirmText = Loc.Get("Driver_Clean_Confirm"),
            CancelText = Loc.Get("Common_Cancel"),
            IsDanger = true,
        });
        if (!ok) return;

        if (!Elevation.IsElevated)
        {
            await RestartElevatedAsync();
            return;
        }

        await controller.StopAsync();
        var cleaned = await Task.Run(driver.Clean);
        ledger.Prune();
        await Info(cleaned ? "Driver_Clean_Done" : "Driver_Clean_Failed");
    }

    /// <summary>The service needs the installed version (Program Files) with its binary next to the app.</summary>
    public bool CanInstallService => EngineHostSelector.ServiceAvailable(paths);

    private string ServiceExe => Path.Combine(paths.AppDirectory, Ferrydpi.Core.Ipc.PipeIdentity.ServiceExe);

    /// <summary>Installs or removes the Windows service (consent, administrator, ledger), then restarts the app in the new mode.</summary>
    public async Task<bool> SetServiceAsync(bool enable)
    {
        var key = enable ? "Service_Enable" : "Service_Disable";
        var ok = await dialogs.ShowAsync(new DialogRequest
        {
            Title = Loc.Get(key + "_Title"),
            Body = Loc.Get(key + "_Body"),
            ConfirmText = Loc.Get(key + "_Confirm"),
            CancelText = Loc.Get("Common_Cancel"),
        });
        if (!ok) return false;
        if (!Elevation.IsElevated)
        {
            await RestartElevatedAsync();
            return false;
        }

        var change = new ServiceChange(ServiceExe);
        var local = controller as ConnectionController;
        var dnsHandedOver = false;
        try
        {
            if (enable)
            {
                await controller.StopAsync(); // One owner: the service takes over the engine.
                // ...and DNS protection. Left on, the service would find our DNS changes, take them for leftovers
                // of a crash and restore the operator's DNS while this app still showed protection as on.
                if (local is not null)
                {
                    await local.ShutdownDnsAsync();
                    dnsHandedOver = true;
                }

                await Task.Run(() => ledger.ApplyAsync(change));
            }
            else if (!await Task.Run(() => ledger.RevertAsync(change)))
            {
                throw new InvalidOperationException("service removal failed");
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Changing the service failed");
            if (dnsHandedOver) await Task.Run(local!.InitializeDnsAsync); // Take DNS protection back.
            await Info("Service_Failed");
            return false;
        }

        await Info("Service_Restart");
        RestartApp();
        return true;
    }

    /// <summary>Adds or removes the sign-in task that starts Ferrydpi in the tray.</summary>
    public async Task<bool> SetLogonTaskAsync(bool enable)
    {
        if (enable)
        {
            var ok = await dialogs.ShowAsync(new DialogRequest
            {
                Title = Loc.Get("Logon_Enable_Title"),
                Body = Loc.Get("Logon_Enable_Body"),
                ConfirmText = Loc.Get("Logon_Enable_Confirm"),
                CancelText = Loc.Get("Common_Cancel"),
            });
            if (!ok) return false;
        }

        if (!Elevation.IsElevated || Environment.ProcessPath is not { } exe || WindowsIdentity.GetCurrent().User?.Value is not { } sid)
        {
            await RestartElevatedAsync();
            return false;
        }

        var change = new ScheduledTaskChange(exe, sid);
        try
        {
            if (enable) await Task.Run(() => ledger.ApplyAsync(change));
            else if (!await Task.Run(() => ledger.RevertAsync(change))) throw new InvalidOperationException("task removal failed");
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Changing the sign-in task failed");
            await Info("Logon_Failed");
            return false;
        }
    }

    /// <summary>Starts a fresh copy (it waits for this one to exit) and closes this one.</summary>
    public static void RestartApp()
    {
        if (Environment.ProcessPath is not { } exe) return;
        Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, ArgumentList = { SingleInstance.RestartedArgument } });
        Application.Current.Shutdown(0);
    }

    public bool IsPortable => paths.IsPortable;

    /// <summary>"Repair / clean" from inside the app (the installed version also has a Start menu entry).</summary>
    public Task RepairAsync() => RunMaintenanceAsync(repair: true);

    /// <summary>Portable version: undo everything Ferrydpi did to Windows, like the uninstaller does.</summary>
    public Task CleanupSystemAsync() => RunMaintenanceAsync(repair: false);

    private async Task RunMaintenanceAsync(bool repair)
    {
        var key = repair ? "Maint_Repair" : "Maint_Cleanup";
        var ok = await dialogs.ShowAsync(new DialogRequest
        {
            Title = Loc.Get(key + "_Title"),
            Body = Loc.Get(key + "_Body"),
            ConfirmText = Loc.Get(key + "_Confirm"),
            CancelText = Loc.Get("Common_Cancel"),
            IsDanger = !repair,
        });
        if (!ok) return;
        if (!Elevation.IsElevated)
        {
            await RestartElevatedAsync();
            return;
        }

        if (!repair) await controller.StopAsync();
        var report = await Task.Run(() => repair ? maintenance.RepairAsync() : maintenance.UninstallCleanupAsync());
        ledger.Prune();
        await dialogs.ShowAsync(new DialogRequest
        {
            Title = Loc.Get(key + "_Title"),
            Body = Loc.Get(report.HasProblems ? "Maint_Repair_Problems" : "Maint_Repair_Done"),
            Items = report.Items.Select(i => i.Detail is null ? Loc.Get("Maint_" + i.Code) : Loc.Format("Maint_" + i.Code, i.Detail)).ToList(),
            ConfirmText = Loc.Get("Common_Ok"),
        });
    }

    /// <summary>User-facing text of a ledger entry.</summary>
    public static string Describe(LedgerEntry entry)
    {
        if (entry.Change is null) return Loc.Format("Change_Unknown", entry.Record.Kind);
        var text = entry.Change.Describe();
        return text.Args.Length == 0 ? Loc.Get(text.Key) : Loc.Format(text.Key, text.Args);
    }

    /// <summary>Undoes every recorded system change, newest first, after the user sees the list and agrees.</summary>
    public async Task RevertAllChangesAsync()
    {
        ledger.Prune();
        var entries = ledger.Entries;
        if (entries.Count == 0)
        {
            await Info("Changes_Nothing");
            return;
        }

        var ok = await dialogs.ShowAsync(new DialogRequest
        {
            Title = Loc.Get("Changes_Revert_Title"),
            Body = Loc.Get("Changes_Revert_Body"),
            Items = entries.Select(Describe).ToList(),
            ConfirmText = Loc.Get("Changes_Revert_Confirm"),
            CancelText = Loc.Get("Common_Cancel"),
            IsDanger = true,
        });
        if (!ok) return;

        // Removing services and drivers needs administrator rights.
        if (!Elevation.IsElevated)
        {
            await RestartElevatedAsync();
            return;
        }

        await controller.StopAsync();
        var result = await Task.Run(() => ledger.RevertAllAsync());
        if (result.AllReverted)
        {
            await Info("Changes_Revert_Done");
            return;
        }

        await dialogs.ShowAsync(new DialogRequest
        {
            Title = Loc.Get("Changes_Revert_Failed_Title"),
            Body = Loc.Get("Changes_Revert_Failed_Body"),
            Items = result.Failed.Select(f => Describe(f.Entry)).ToList(),
            ConfirmText = Loc.Get("Common_Ok"),
        });
    }

    /// <summary>Starts Discord through the local proxy, closing a running Discord only after the user agrees.</summary>
    public async Task OpenDiscordAsync(IPEndPoint proxy)
    {
        var install = discord.FindInstalls().FirstOrDefault();
        if (install is null)
        {
            await dialogs.ShowAsync(new DialogRequest
            {
                Title = Loc.Get("Discord_NotFound_Title"),
                Body = Loc.Format("Discord_NotFound_Body", proxy),
                ConfirmText = Loc.Get("Common_Ok"),
            });
            return;
        }

        if (discord.Running(install).Count > 0)
        {
            var ok = await dialogs.ShowAsync(new DialogRequest
            {
                Title = Loc.Get("Discord_Restart_Title"),
                Body = Loc.Get("Discord_Restart_Body"),
                ConfirmText = Loc.Get("Discord_Restart_Confirm"),
                CancelText = Loc.Get("Common_Cancel"),
            });
            if (!ok) return;
            if (!await Task.Run(() => discord.CloseRunning(install)))
            {
                await Info("Discord_Launch_Failed");
                return;
            }
        }

        if (!discord.Launch(install, proxy)) await Info("Discord_Launch_Failed");
    }

    /// <summary>Explains why zapret cannot run here and offers the driver-free mode.</summary>
    public async Task SuggestSafeModeAsync(EngineErrorKind reason)
    {
        var ok = await dialogs.ShowAsync(new DialogRequest
        {
            Title = Loc.Get("SafeMode_Title"),
            Body = Loc.Get(reason == EngineErrorKind.CrashedRepeatedly ? "SafeMode_Body_Crash" : "SafeMode_Body_Driver") + "\n\n" + Loc.Get("SafeMode_Body_Limits"),
            ConfirmText = Loc.Get("SafeMode_Confirm"),
            CancelText = Loc.Get("FirstRun_Later"),
        });
        if (!ok) return;
        controller.SetMode(EngineMode.SafeOnly);
        await controller.SearchAsync(fullScan: false);
    }

    public async Task CreateReportAsync()
    {
        var ok = await dialogs.ShowAsync(new DialogRequest
        {
            Title = Loc.Get("Report_Title"),
            Body = Loc.Get("Report_Body"),
            Items = reports.PlannedContents(),
            ConfirmText = Loc.Get("Report_Choose"),
            CancelText = Loc.Get("Common_Cancel"),
        });
        if (!ok) return;

        var dialog = new SaveFileDialog
        {
            FileName = $"ferrydpi-report-{DateTime.Now:yyyyMMdd-HHmm}.zip",
            Filter = "Zip (*.zip)|*.zip",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        };
        if (dialog.ShowDialog(Application.Current.MainWindow) != true) return;

        try
        {
            var snapshot = Snapshot();
            await Task.Run(() => reports.Build(dialog.FileName, snapshot));
            logger.LogInformation("Diagnostic report created");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Diagnostic report failed");
            await Info("Report_Failed");
            return;
        }

        var issue = await dialogs.ShowAsync(new DialogRequest
        {
            Title = Loc.Get("Report_Done_Title"),
            Body = Loc.Get("Report_Done_Body"),
            ConfirmText = Loc.Get("Report_OpenIssue"),
            CancelText = Loc.Get("Common_Close"),
        });
        if (issue) OpenUrl($"{RepositoryUrl}/issues/new?template=sorun-bildirimi.yml");
        OpenFolder(Path.GetDirectoryName(dialog.FileName)!);
    }

    /// <summary>Opens a web page. Only https addresses: the shell would otherwise run anything it is given.</summary>
    public static void OpenUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return;
        Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    public static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path }, UseShellExecute = false });
    }

    public Task Info(string key) => dialogs.ShowAsync(new DialogRequest
    {
        Title = Loc.Get(key + "_Title"),
        Body = Loc.Get(key + "_Body"),
        ConfirmText = Loc.Get("Common_Ok"),
    });

    private DiagnosticSnapshot Snapshot()
    {
        var s = settings.Current;
        var check = integrity.Verify(ZapretEngine.EngineId, force: true);
        var driverStates = driver.Query();
        var summary = new List<KeyValuePair<string, string>>
        {
            new("Ferrydpi", Version),
            new("Windows", Environment.OSVersion.Version.ToString()),
            new("Architecture", System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString()),
            new("Language", Loc.Instance.LanguageCode),
            new("Portable", paths.IsPortable.ToString()),
            new("Elevated", Elevation.IsElevated.ToString()),
            new("Operator", asn.Current is { } a ? $"{a.DisplayName} (AS{a.Asn})" : "unknown"),
            new("Strategy list", $"v{catalog.ListVersion} ({catalog.Source})"),
            new("Engine mode", s.EngineMode.ToString()),
            new("Strategy", s.SelectedStrategies.TryGetValue("discord", out var sel) ? string.Join(", ", sel.StrategyIds) : "none"),
            new("Connection", controller.Status.State + " " + controller.Status.Problem),
            new("Engine", $"{controller.Status.Engine ?? "-"} {controller.Status.EngineError?.Kind} via {controller.Host}"),
            new("Engine files", check.IsOk ? $"ok ({check.Version})" : string.Join("; ", check.Issues.Select(i => $"{i.RelativePath} {i.Problem}"))),
            new("Conflicts", string.Join(", ", conflicts.Detect(new HashSet<int>()).Select(c => $"{c.ProcessName} {c.Kind}")) is { Length: > 0 } c ? c : "none"),
            new("WinDivert", string.Join(", ", driverStates.Select(kv => $"{kv.Key}={kv.Value}"))),
            new("Health", controller.Status.Health is { } h ? $"{h.State} (failures {h.Failures})" : "off"),
            new("DNS protection", $"{controller.Dns.State} {controller.Dns.ProviderId} {controller.Dns.Mode} {controller.Dns.Error}"),
        };
        summary.AddRange(healthHistory.Summary());

        var probes = JsonSerializer.Serialize(controller.LastFinderResult, AtomicFile.JsonOptions);
        var settingsJson = JsonSerializer.Serialize(s, AtomicFile.JsonOptions);
        return new DiagnosticSnapshot(summary, probes, settingsJson);
    }
}

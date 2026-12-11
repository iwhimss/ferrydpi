using System.Diagnostics;
using System.ServiceProcess;
using Ferrydpi.Core.Changes;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Engines.ByeDpi;
using Ferrydpi.Core.Engines.Zapret;
using Ferrydpi.Core.Paths;
using Ferrydpi.Core.Platform;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Maintenance;

/// <summary>One line of a maintenance report: a resource key ("Maint_" + Code) and an optional detail.</summary>
public sealed record MaintenanceItem(string Code, string? Detail = null, bool Problem = false);

public sealed record MaintenanceReport(IReadOnlyList<MaintenanceItem> Items)
{
    public bool HasProblems => Items.Any(i => i.Problem);
}

/// <summary>
/// "Remove everything Ferrydpi did" (uninstaller, portable cleanup) and "Repair / clean" (half-finished or damaged state).
/// Both touch only our own processes, our own ledger entries and an unused WinDivert service.
/// </summary>
public sealed class SystemMaintenance(
    ChangeLedger ledger,
    WinDivertService driver,
    EngineIntegrity integrity,
    AppPaths paths,
    ILogger<SystemMaintenance>? logger = null,
    Dns.DnsLedger? dnsLedger = null,
    Dns.IAdapterDns? adapterDns = null,
    Dns.Win11NativeDoh? nativeDoh = null)
{
    /// <summary>DNS changes from the ledger are undone (the process that owned them is gone or already restored).</summary>
    private void RestoreDns(List<MaintenanceItem> items)
    {
        if (dnsLedger is null || adapterDns is null || !dnsLedger.HasPendingChanges) return;
        var failed = Dns.DnsRestore.Run(dnsLedger, adapterDns, nativeDoh);
        items.Add(failed.Count == 0 ? new MaintenanceItem("DnsRestored") : new MaintenanceItem("DnsRestoreFailed", failed.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), Problem: true));
    }

    private readonly ILogger _logger = (ILogger?)logger ?? NullLogger.Instance;

    public async Task<MaintenanceReport> UninstallCleanupAsync(CancellationToken cancellationToken = default)
    {
        var items = new List<MaintenanceItem>();
        _logger.LogInformation("Uninstall cleanup started");

        // The service owns the engine; stop it first so nothing restarts what we stop next.
        await Revert(new ServiceChange(Path.Combine(paths.AppDirectory, Ipc.PipeIdentity.ServiceExe)), "ServiceRemoved", items, cancellationToken).ConfigureAwait(false);
        StopOurEngines(items, force: true);
        RestoreDns(items);

        var result = await ledger.RevertAllAsync(cancellationToken).ConfigureAwait(false);
        items.AddRange(result.Reverted.Select(e => new MaintenanceItem("Reverted", e.Record.Kind)));
        items.AddRange(result.Failed.Select(f => new MaintenanceItem("RevertFailed", f.Entry.Record.Kind, Problem: true)));

        // Entries may be missing (older version, deleted data folder): check Windows itself too.
        if (Environment.ProcessPath is { } exe && System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value is { } sid)
        {
            await Revert(new ScheduledTaskChange(exe, sid), "TaskRemoved", items, cancellationToken).ConfigureAwait(false);
        }

        CleanUnusedDriver(items);
        _logger.LogInformation("Uninstall cleanup finished: {Items}", string.Join(", ", items.Select(i => i.Code)));
        return new MaintenanceReport(items);
    }

    public async Task<MaintenanceReport> RepairAsync(CancellationToken cancellationToken = default)
    {
        var items = new List<MaintenanceItem>();
        _logger.LogInformation("Repair started");

        // A running service legitimately runs winws; only orphans are stopped.
        if (!ServiceRunning())
        {
            StopOurEngines(items, force: false);
            RestoreDns(items);
        }

        var interrupted = await ledger.RecoverInterruptedAsync(cancellationToken).ConfigureAwait(false);
        items.AddRange(interrupted.Select(e => new MaintenanceItem("Interrupted", e.Record.Kind)));
        var pruned = ledger.Prune();
        if (pruned > 0) items.Add(new MaintenanceItem("Pruned", pruned.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        // Adopt a service that exists but is not recorded (so it can be removed later); drop one whose binary is gone.
        if (ServiceChange.IsInstalled())
        {
            var change = new ServiceChange(Path.Combine(paths.AppDirectory, Ipc.PipeIdentity.ServiceExe));
            if (!File.Exists(Path.Combine(paths.AppDirectory, Ipc.PipeIdentity.ServiceExe))) await Revert(change, "ServiceRemoved", items, cancellationToken).ConfigureAwait(false);
            else if (ledger.Entries.All(e => e.Record.Kind != ServiceChange.KindName)) ledger.Observe(change);
        }

        foreach (var engine in new[] { ZapretEngine.EngineId, ByeDpiEngine.EngineId })
        {
            var check = integrity.Verify(engine, force: true);
            if (check.IsOk) continue;
            items.Add(new MaintenanceItem(check.LooksLikeAntivirus ? "EngineQuarantined" : "EngineDamaged", engine, Problem: true));
        }

        if (!ServiceRunning()) CleanUnusedDriver(items);
        if (items.Count == 0) items.Add(new MaintenanceItem("AllGood"));
        _logger.LogInformation("Repair finished: {Items}", string.Join(", ", items.Select(i => i.Code + (i.Detail is null ? "" : ":" + i.Detail))));
        return new MaintenanceReport(items);
    }

    private static bool ServiceRunning()
    {
        if (!ServiceChange.IsInstalled()) return false;
        try
        {
            using var sc = new ServiceController(ServiceChange.ServiceName);
            return sc.Status == ServiceControllerStatus.Running;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private async Task Revert(IChange change, string code, List<MaintenanceItem> items, CancellationToken ct)
    {
        if (!change.Verify()) return;
        if (await ledger.RevertAsync(change, ct).ConfigureAwait(false)) items.Add(new MaintenanceItem(code));
        else items.Add(new MaintenanceItem("RevertFailed", change.Kind, Problem: true));
    }

    /// <summary>Stops winws/ciadpi started from our engines folder (never another tool's copy).</summary>
    private void StopOurEngines(List<MaintenanceItem> items, bool force)
    {
        foreach (var p in ProcessList.Snapshot())
        {
            if (p.Name is not ("winws" or "ciadpi")) continue;
            if (p.ImagePath is null || !p.ImagePath.StartsWith(paths.EnginesDirectory, StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                using var proc = Process.GetProcessById(p.Pid);
                proc.Kill();
                proc.WaitForExit(5000);
                items.Add(new MaintenanceItem("EngineStopped", p.Name));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                _logger.LogWarning(ex, "Could not stop {Name}", p.Name);
                if (force) items.Add(new MaintenanceItem("EngineStopFailed", p.Name, Problem: true));
            }
        }
    }

    /// <summary>Removes the WinDivert service only when no running program could be using it.</summary>
    private void CleanUnusedDriver(List<MaintenanceItem> items)
    {
        if (driver.Overall() == DriverState.NotInstalled) return;
        var users = ProcessList.Snapshot().Where(p => p.Name == "winws" || ConflictDetector.IsDpiToolName(p.Name)).Select(p => p.Name).Distinct().ToList();
        if (users.Count > 0)
        {
            items.Add(new MaintenanceItem("DriverInUse", string.Join(", ", users)));
            return;
        }

        items.Add(driver.Clean() ? new MaintenanceItem("DriverRemoved") : new MaintenanceItem("DriverRemoveFailed", Problem: true));
    }
}

/// <summary>Windows restore point before system changes; skipped (with a reason) when System Protection is off.</summary>
public static class RestorePoint
{
    public static MaintenanceItem Create(string description)
    {
        var r = SystemCommand.Run(@"WindowsPowerShell\v1.0\powershell.exe",
            ["-NoProfile", "-NonInteractive", "-Command", $"Checkpoint-Computer -Description '{description.Replace("'", "", StringComparison.Ordinal)}' -RestorePointType APPLICATION_INSTALL -ErrorAction Stop"],
            TimeSpan.FromMinutes(3));
        return r.Succeeded ? new MaintenanceItem("RestorePointCreated") : new MaintenanceItem("RestorePointSkipped", Problem: true);
    }
}

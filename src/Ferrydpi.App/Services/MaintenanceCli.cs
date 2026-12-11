using System.Windows;
using Ferrydpi.App.Localization;
using Ferrydpi.Core.Maintenance;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ferrydpi.App.Services;

/// <summary>
/// Window-less modes used by the installer and the Start menu:
/// <c>--uninstall-cleanup</c> (uninstaller, silent), <c>--repair</c> ("Repair / clean", shows a summary),
/// <c>--create-restore-point</c> (installer option).
/// </summary>
public static class MaintenanceCli
{
    public const string Uninstall = "--uninstall-cleanup";
    public const string Repair = "--repair";
    public const string RestorePointArg = "--create-restore-point";

    public static string? Parse(string[] args) => args.FirstOrDefault(a => a is Uninstall or Repair or RestorePointArg);

    /// <returns>Process exit code: 0 done, 1 something could not be done.</returns>
    public static int Run(string mode, IServiceProvider services)
    {
        var logger = services.GetRequiredService<ILogger<App>>();
        logger.LogInformation("Maintenance mode {Mode}", mode);
        var maintenance = services.GetRequiredService<SystemMaintenance>();
        try
        {
            switch (mode)
            {
                case Uninstall:
                    return Task.Run(() => maintenance.UninstallCleanupAsync()).GetAwaiter().GetResult().HasProblems ? 1 : 0; // off the UI thread (no dispatcher deadlock)
                case RestorePointArg:
                    return RestorePoint.Create("Ferrydpi").Problem ? 1 : 0;
                default:
                    var report = Task.Run(() => maintenance.RepairAsync()).GetAwaiter().GetResult();
                    var lines = report.Items.Select(i => "- " + (i.Detail is null ? Loc.Get("Maint_" + i.Code) : Loc.Format("Maint_" + i.Code, i.Detail)));
                    MessageBox.Show(Loc.Get(report.HasProblems ? "Maint_Repair_Problems" : "Maint_Repair_Done") + "\n\n" + string.Join("\n", lines),
                        Loc.Get("Maint_Repair_Title"), MessageBoxButton.OK, report.HasProblems ? MessageBoxImage.Warning : MessageBoxImage.Information);
                    return report.HasProblems ? 1 : 0;
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Maintenance mode {Mode} failed", mode);
            return 1;
        }
    }
}

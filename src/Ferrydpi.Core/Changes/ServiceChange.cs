using System.ServiceProcess;
using Ferrydpi.Core.Platform;

namespace Ferrydpi.Core.Changes;

/// <summary>
/// The optional "FerrydpiService" Windows service: automatic (delayed) start, restarts after the first two
/// failures. Its image path is quoted and points at the install folder under Program Files.
/// </summary>
public sealed class ServiceChange(string serviceExe) : IChange
{
    public const string KindName = "windows-service";

    public const string ServiceName = "FerrydpiService";

    public string Kind => KindName;

    public string Key => ServiceName;

    public IReadOnlyDictionary<string, string> Data { get; } = new Dictionary<string, string> { ["exe"] = serviceExe };

    public static bool IsInstalled() => ServiceController.GetServices().Any(s => s.ServiceName.Equals(ServiceName, StringComparison.OrdinalIgnoreCase));

    public Task ApplyAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(serviceExe)) throw new FileNotFoundException("Service binary missing", serviceExe);
        Require(SystemCommand.Run("sc.exe", ["create", ServiceName, "binPath=", $"\"{serviceExe}\"", "start=", "delayed-auto", "DisplayName=", "Ferrydpi"]), "create");
        Require(SystemCommand.Run("sc.exe", ["description", ServiceName, "Ferrydpi: starts the saved Discord strategy when Windows starts."]), "description");
        Require(SystemCommand.Run("sc.exe", ["failure", ServiceName, "reset=", "86400", "actions=", "restart/5000/restart/5000//"]), "failure");
        using var sc = new ServiceController(ServiceName);
        sc.Start();
        sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
        return Task.CompletedTask;
    }

    public Task RevertAsync(CancellationToken cancellationToken = default)
    {
        if (!IsInstalled()) return Task.CompletedTask;
        using (var sc = new ServiceController(ServiceName))
        {
            if (sc.Status is not (ServiceControllerStatus.Stopped or ServiceControllerStatus.StopPending)) sc.Stop();
            sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
        }

        Require(SystemCommand.Run("sc.exe", ["delete", ServiceName]), "delete");
        return Task.CompletedTask;
    }

    public bool Verify() => IsInstalled();

    public ChangeText Describe() => new("Change_" + KindName);

    private static void Require(CommandResult r, string step)
    {
        if (!r.Succeeded) throw new InvalidOperationException($"sc {step} failed ({r.ExitCode}): {r.Output}");
    }
}

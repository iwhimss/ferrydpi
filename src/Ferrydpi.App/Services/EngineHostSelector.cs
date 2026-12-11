using Ferrydpi.Core.Changes;
using Ferrydpi.Core.Ipc;
using Ferrydpi.Core.Paths;
using System.ServiceProcess;

namespace Ferrydpi.App.Services;

/// <summary>
/// Decides where the engine runs. Service installed: the service owns the engine and the UI talks over the
/// control pipe (the service is started if it is stopped). Otherwise the engine runs inside the app as before.
/// </summary>
public static class EngineHostSelector
{
    public static bool ServiceAvailable(AppPaths paths) =>
        !paths.IsPortable && File.Exists(Path.Combine(paths.AppDirectory, PipeIdentity.ServiceExe));

    public static async Task<RemoteConnection?> TryServiceAsync(AppPaths paths, Microsoft.Extensions.Logging.ILogger logger)
    {
        if (paths.IsPortable || !ServiceChange.IsInstalled()) return null;
        try
        {
            using var sc = new ServiceController(ServiceChange.ServiceName);
            if (sc.Status != ServiceControllerStatus.Running)
            {
                Microsoft.Extensions.Logging.LoggerExtensions.LogInformation(logger, "Starting the Ferrydpi service");
                if (sc.Status == ServiceControllerStatus.Stopped) sc.Start();
                sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10));
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ServiceProcess.TimeoutException or System.ComponentModel.Win32Exception)
        {
            Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(logger, "The Ferrydpi service could not be started: {Error}", ex.Message);
        }

        return await RemoteConnection.TryConnectAsync(
            image => PipeIdentity.IsOurBinary(image, paths.AppDirectory, PipeIdentity.ServiceExe),
            TimeSpan.FromSeconds(5), logger: logger).ConfigureAwait(false);
    }
}

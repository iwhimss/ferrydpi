using System.ComponentModel;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using Microsoft.Extensions.Logging;

namespace Ferrydpi.Core.Platform;

public enum DriverState { NotInstalled, Stopped, Running, Unknown }

/// <summary>
/// The WinDivert kernel driver registers itself as a service when winws first opens it.
/// We can query it and, after explicit user consent, stop and delete it ("clean driver").
/// </summary>
public sealed class WinDivertService(ILogger<WinDivertService> logger)
{
    public static readonly string[] ServiceNames = ["WinDivert", "WinDivert14"];

    public IReadOnlyDictionary<string, DriverState> Query()
    {
        var result = new Dictionary<string, DriverState>();
        foreach (var name in ServiceNames)
        {
            result[name] = QueryOne(name);
        }

        return result;
    }

    public DriverState Overall()
    {
        var states = Query().Values.ToList();
        if (states.Contains(DriverState.Running)) return DriverState.Running;
        if (states.Contains(DriverState.Stopped)) return DriverState.Stopped;
        if (states.Contains(DriverState.Unknown)) return DriverState.Unknown;
        return DriverState.NotInstalled;
    }

    /// <summary>
    /// Stops and deletes the driver services. Caller must stop our engines first and must have the
    /// user's consent. Requires elevation. Returns false if a service could not be removed.
    /// </summary>
    public bool Clean()
    {
        var ok = true;
        foreach (var name in ServiceNames)
        {
            if (QueryOne(name) == DriverState.NotInstalled) continue;
            try
            {
                using (var sc = new ServiceController(name))
                {
                    if (sc.Status != ServiceControllerStatus.Stopped)
                    {
                        sc.Stop();
                        sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(5));
                    }
                }

                Delete(name);
                logger.LogInformation("Driver service {Name} removed", name);
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or System.ServiceProcess.TimeoutException)
            {
                logger.LogWarning(ex, "Could not remove driver service {Name}", name);
                ok = false;
            }
        }

        return ok;
    }

    private static DriverState QueryOne(string name)
    {
        try
        {
            using var sc = new ServiceController(name);
            return sc.Status switch
            {
                ServiceControllerStatus.Running => DriverState.Running,
                ServiceControllerStatus.Stopped => DriverState.Stopped,
                _ => DriverState.Unknown,
            };
        }
        catch (InvalidOperationException)
        {
            return DriverState.NotInstalled;
        }
    }

    private static void Delete(string name)
    {
        const uint scManagerConnect = 0x0001;
        const uint delete = 0x00010000;
        var manager = OpenSCManager(null, null, scManagerConnect);
        if (manager == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            var service = OpenService(manager, name, delete);
            if (service == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                // 1072 = already marked for deletion; fine.
                if (!DeleteService(service) && Marshal.GetLastWin32Error() != 1072) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally
            {
                CloseServiceHandle(service);
            }
        }
        finally
        {
            CloseServiceHandle(manager);
        }
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenSCManager(string? machine, string? database, uint access);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenService(IntPtr manager, string name, uint access);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool DeleteService(IntPtr service);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CloseServiceHandle(IntPtr handle);
}

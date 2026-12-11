using System.Diagnostics;
using System.Security.Principal;

namespace Ferrydpi.Core.Platform;

public static class Elevation
{
    public static bool IsElevated
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    /// <summary>Starts this executable again with "runas". Returns false if the user declined UAC.</summary>
    public static bool TryRestartElevated(string arguments = Lifecycle.SingleInstance.RestartedArgument)
    {
        var exe = Environment.ProcessPath;
        if (exe is null)
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo(exe, arguments) { UseShellExecute = true, Verb = "runas" });
            return true;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false; // user cancelled the UAC prompt
        }
    }
}

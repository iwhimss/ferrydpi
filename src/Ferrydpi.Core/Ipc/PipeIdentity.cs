using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Ferrydpi.Core.Platform;

namespace Ferrydpi.Core.Ipc;

/// <summary>Pipe name, access list and "who is on the other end" checks shared by server and client.</summary>
public static partial class PipeIdentity
{
    public const string ControlPipe = "Ferrydpi.Control.v1";

    public const string ServiceExe = "Ferrydpi.Service.exe";

    public const string AppExe = "Ferrydpi.exe";

    /// <summary>Only SYSTEM and Administrators may connect. The UI runs elevated; a standard user cannot reach the service.</summary>
    public static PipeSecurity ServiceOnly()
    {
        var s = new PipeSecurity();
        s.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        s.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        return s;
    }

    /// <summary>True when the image is <paramref name="exeName"/> inside <paramref name="directory"/> (the install folder).</summary>
    public static bool IsOurBinary(string? imagePath, string directory, string exeName)
    {
        if (string.IsNullOrEmpty(imagePath)) return false;
        try
        {
            var full = Path.GetFullPath(imagePath);
            var expected = Path.GetFullPath(Path.Combine(directory, exeName));
            return string.Equals(full, expected, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    public static string? ClientImage(NamedPipeServerStream pipe) =>
        GetNamedPipeClientProcessId(pipe.SafePipeHandle, out var pid) ? ProcessList.ImagePathOf((int)pid) : null;

    public static string? ServerImage(NamedPipeClientStream pipe) =>
        GetNamedPipeServerProcessId(pipe.SafePipeHandle, out var pid) ? ProcessList.ImagePathOf((int)pid) : null;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetNamedPipeClientProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, out uint clientProcessId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetNamedPipeServerProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, out uint serverProcessId);
}

using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Extensions.Logging;

namespace Ferrydpi.Core.Platform;

/// <summary>
/// Locks a machine-wide folder to SYSTEM and Administrators (full) and Users (read). %ProgramData% lets standard
/// users create files in new subfolders by default; the service reads settings, strategies and hostlists from here.
/// </summary>
public static class SecureDirectory
{
    public static void Restrict(string path, ILogger? logger = null)
    {
        var dir = Directory.CreateDirectory(path);
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            foreach (var sid in new[] { WellKnownSidType.LocalSystemSid, WellKnownSidType.BuiltinAdministratorsSid })
            {
                security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid, null), FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            }

            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null),
                FileSystemRights.ReadAndExecute, inherit, PropagationFlags.None, AccessControlType.Allow));
            dir.SetAccessControl(security);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PrivilegeNotHeldException or InvalidOperationException)
        {
            logger?.LogWarning("Could not restrict {Path}: {Reason}", path, ex.Message);
            return;
        }

        try
        {
            // A folder a standard user pre-created would stay theirs (owners can rewrite the DACL).
            var owner = new DirectorySecurity();
            owner.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
            dir.SetAccessControl(owner);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or PrivilegeNotHeldException or InvalidOperationException)
        {
            logger?.LogInformation("Could not take ownership of {Path}: {Reason}", path, ex.Message);
        }
    }

    /// <summary>True when every access rule on the folder is one <see cref="Restrict"/> writes (used by repair and tests).</summary>
    public static bool IsRestricted(string path)
    {
        if (!OperatingSystem.IsWindows() || !Directory.Exists(path)) return false;
        var rules = new DirectoryInfo(path).GetAccessControl().GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>();
        var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
        return rules.All(r => r.AccessControlType == AccessControlType.Allow
                              && (r.IdentityReference != users || (r.FileSystemRights & (FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.Delete | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership)) == 0));
    }
}

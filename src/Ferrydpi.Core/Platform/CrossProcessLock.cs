using System.Security.AccessControl;
using System.Security.Principal;

namespace Ferrydpi.Core.Platform;

/// <summary>
/// Named mutex shared by the app and the service. Only SYSTEM and Administrators may open it,
/// so a standard user cannot hold it to block either process.
/// </summary>
public sealed class CrossProcessLock : IDisposable
{
    private readonly Mutex _mutex;
    private bool _held;

    private CrossProcessLock(Mutex mutex, bool held)
    {
        _mutex = mutex;
        _held = held;
    }

    public static CrossProcessLock Acquire(string name, TimeSpan? timeout = null)
    {
        var mutex = Open(name);
        bool held;
        try
        {
            held = mutex.WaitOne(timeout ?? TimeSpan.FromSeconds(5));
        }
        catch (AbandonedMutexException)
        {
            held = true; // The other process died while holding it; the file write is atomic, so continuing is safe.
        }

        if (!held)
        {
            mutex.Dispose();
            throw new TimeoutException($"Lock {name} is busy");
        }

        return new CrossProcessLock(mutex, true);
    }

    private static Mutex Open(string name)
    {
        try
        {
            var security = new MutexSecurity();
            security.AddAccessRule(new MutexAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), MutexRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new MutexAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), MutexRights.FullControl, AccessControlType.Allow));
            return MutexAcl.Create(false, name, out _, security);
        }
        catch (UnauthorizedAccessException)
        {
            // Not elevated (Debug builds, tests): fall back to a per-session lock.
            return new Mutex(false, name.Replace(@"Global\", @"Local\", StringComparison.Ordinal));
        }
    }

    public void Dispose()
    {
        if (_held)
        {
            _mutex.ReleaseMutex();
            _held = false;
        }

        _mutex.Dispose();
    }
}

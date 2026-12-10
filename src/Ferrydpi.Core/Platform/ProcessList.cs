using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Ferrydpi.Core.Platform;

/// <summary>A running process with its image path, when Windows lets us read it.</summary>
public sealed record RunningProcess(int Pid, string Name, string? ImagePath);

public static class ProcessList
{
    public static IEnumerable<RunningProcess> Snapshot()
    {
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                yield return new RunningProcess(p.Id, p.ProcessName, ImagePathOf(p.Id));
            }
        }
    }

    /// <summary>Works across integrity levels (PROCESS_QUERY_LIMITED_INFORMATION), unlike Process.MainModule.</summary>
    public static string? ImagePathOf(int pid)
    {
        const uint queryLimitedInformation = 0x1000;
        var handle = OpenProcess(queryLimitedInformation, false, pid);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var buffer = new StringBuilder(1024);
            var size = buffer.Capacity;
            return QueryFullProcessImageName(handle, 0, buffer, ref size) ? buffer.ToString(0, size) : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
}

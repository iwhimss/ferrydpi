using System.Diagnostics;
using System.Globalization;

namespace Ferrydpi.Updater;

/// <summary>
/// Runs from the staged NEW version: waits for the old Ferrydpi to exit, moves the old files into
/// <c>previous\</c>, copies the new ones in (never touching <c>data\</c>), starts the new Ferrydpi and waits for it
/// to report a good start. Anything else puts the old files back and starts the old version.
/// Exit codes: 0 updated, 2 old app did not exit, 3 swap failed (restored), 4 new version failed (restored).
/// </summary>
internal static class Program
{
    internal static readonly string[] Keep = ["data", "previous"];
    private const string AppExe = "Ferrydpi.exe";
    private static readonly TimeSpan ExitWait = TimeSpan.FromSeconds(60);
    private static TimeSpan _startWait = TimeSpan.FromSeconds(90);
    private static string? _log;

    private static int Main(string[] args)
    {
        var a = Args(args);
        _log = a.GetValueOrDefault("log");
        if (a.TryGetValue("start-wait", out var w) && int.TryParse(w, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)) _startWait = TimeSpan.FromSeconds(seconds);
        if (!a.TryGetValue("source", out var source) || !a.TryGetValue("target", out var target) || !a.TryGetValue("ok-file", out var okFile))
        {
            Log("Missing arguments");
            return 1;
        }

        Log($"Update {source} -> {target}");
        if (a.TryGetValue("pid", out var pidText) && int.TryParse(pidText, NumberStyles.None, CultureInfo.InvariantCulture, out var pid) && !WaitForExit(pid))
        {
            Log("Ferrydpi did not exit; nothing changed");
            return 2;
        }

        var backup = Path.Combine(target, "previous");
        var moved = new List<string>();
        var copied = new List<string>();
        try
        {
            if (Directory.Exists(backup)) Directory.Delete(backup, recursive: true);
            Directory.CreateDirectory(backup);
            foreach (var entry in Entries(target))
            {
                var dest = Path.Combine(backup, Path.GetFileName(entry));
                Move(entry, dest);
                moved.Add(Path.GetFileName(entry));
            }

            foreach (var entry in Entries(source))
            {
                var dest = Path.Combine(target, Path.GetFileName(entry));
                copied.Add(Path.GetFileName(entry));
                Copy(entry, dest);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log("Swap failed: " + ex.Message);
            Restore(target, backup, copied, moved);
            Launch(target, "--update-failed");
            return 3;
        }

        TryDelete(okFile);
        var process = Launch(target, "--updated");
        if (WaitForOk(process, okFile))
        {
            Log("New version started");
            return 0;
        }

        Log("New version did not start; restoring the previous one");
        try
        {
            if (process is { HasExited: false }) process.Kill(entireProcessTree: true);
            process?.WaitForExit(10000);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }

        Restore(target, backup, copied, moved);
        Launch(target, "--update-failed");
        return 4;
    }

    /// <summary>Top-level entries of an app folder that belong to the program (not data or the backup).</summary>
    internal static IEnumerable<string> Entries(string dir) =>
        Directory.EnumerateFileSystemEntries(dir).Where(e => !Keep.Contains(Path.GetFileName(e), StringComparer.OrdinalIgnoreCase)).ToList();

    internal static void Restore(string target, string backup, List<string> copied, List<string> moved)
    {
        foreach (var name in copied) TryDelete(Path.Combine(target, name));
        foreach (var name in moved)
        {
            try
            {
                Move(Path.Combine(backup, name), Path.Combine(target, name));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log($"Cannot restore {name}: {ex.Message}");
            }
        }
    }

    private static bool WaitForExit(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            return p.WaitForExit(ExitWait);
        }
        catch (ArgumentException)
        {
            return true; // already gone
        }
    }

    private static bool WaitForOk(Process? process, string okFile)
    {
        var deadline = DateTime.UtcNow + _startWait;
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(okFile)) return true;
            if (process is null || process.HasExited) return File.Exists(okFile);
            Thread.Sleep(500);
        }

        return false;
    }

    private static Process? Launch(string target, string arg)
    {
        try
        {
            var psi = new ProcessStartInfo(Path.Combine(target, AppExe)) { UseShellExecute = true, WorkingDirectory = target };
            psi.ArgumentList.Add(arg);
            return Process.Start(psi);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Log("Cannot start Ferrydpi: " + ex.Message);
            return null;
        }
    }

    private static void Move(string from, string to)
    {
        // Antivirus scanners briefly hold freshly written files; retry a few times.
        for (var i = 0; ; i++)
        {
            try
            {
                if (Directory.Exists(from)) Directory.Move(from, to);
                else File.Move(from, to);
                return;
            }
            catch (IOException) when (i < 10)
            {
                Thread.Sleep(500);
            }
        }
    }

    private static void Copy(string from, string to)
    {
        if (File.Exists(from))
        {
            File.Copy(from, to, overwrite: true);
            return;
        }

        Directory.CreateDirectory(to);
        foreach (var e in Directory.EnumerateFileSystemEntries(from)) Copy(e, Path.Combine(to, Path.GetFileName(e)));
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
            else if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log($"Cannot delete {path}: {ex.Message}");
        }
    }

    private static Dictionary<string, string> Args(string[] args)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            if (args[i].StartsWith("--", StringComparison.Ordinal)) d[args[i][2..]] = args[i + 1];
        }

        return d;
    }

    private static void Log(string message)
    {
        if (_log is null) return;
        try
        {
            File.AppendAllText(_log, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
        }
        catch (IOException)
        {
        }
    }
}

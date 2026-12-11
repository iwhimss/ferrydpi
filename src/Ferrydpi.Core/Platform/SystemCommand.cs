using System.Diagnostics;

namespace Ferrydpi.Core.Platform;

public sealed record CommandResult(int ExitCode, string Output)
{
    public bool Succeeded => ExitCode == 0;
}

/// <summary>Runs a Windows tool from System32 with an argument list (never a shell string).</summary>
public static class SystemCommand
{
    public static string System32(string exe) => Path.Combine(Environment.SystemDirectory, exe);

    public static CommandResult Run(string exe, IEnumerable<string> args, TimeSpan? timeout = null)
    {
        var psi = new ProcessStartInfo(System32(exe))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new InvalidOperationException($"{exe} did not start");
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(timeout ?? TimeSpan.FromSeconds(30)))
        {
            try
            {
                p.Kill();
            }
            catch (InvalidOperationException)
            {
            }

            return new CommandResult(-1, "timeout");
        }

        return new CommandResult(p.ExitCode, (stdout.Result + stderr.Result).Trim());
    }
}

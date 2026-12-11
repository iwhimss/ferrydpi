using System.Diagnostics;
using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Dns;

/// <summary>Runs a system tool and returns (exit code, output). Abstracted so DNS changes can be tested without touching the machine.</summary>
public interface ICommandRunner
{
    (int ExitCode, string Output) Run(string fileName, IReadOnlyList<string> arguments);
}

public sealed class ProcessCommandRunner : ICommandRunner
{
    public (int ExitCode, string Output) Run(string fileName, IReadOnlyList<string> arguments)
    {
        var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, fileName))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in arguments) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new InvalidOperationException($"{fileName} did not start");
        var output = p.StandardOutput.ReadToEndAsync();
        var error = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(15000))
        {
            p.Kill();
            return (-1, "timeout");
        }

        return (p.ExitCode, output.Result + error.Result);
    }
}

/// <summary>
/// Windows 11 path: registers the provider's addresses as DoH servers (auto-upgrade on, no UDP fallback) with
/// netsh. Windows ships some of these registrations already; only the ones Ferrydpi adds are removed again.
/// </summary>
public sealed class Win11NativeDoh(ICommandRunner runner, ILogger<Win11NativeDoh>? logger = null)
{
    private readonly ILogger _logger = (ILogger?)logger ?? NullLogger.Instance;

    /// <summary>Windows 11 (build 22000) and later have DoH in the DNS client.</summary>
    public static bool IsSupported(Version? os = null)
    {
        os ??= Environment.OSVersion.Version;
        return os.Major > 10 || (os.Major == 10 && os.Build >= 22000);
    }

    public bool IsRegistered(IPAddress server)
    {
        var (code, output) = runner.Run("netsh.exe", ["dns", "show", "encryption", $"server={server}"]);
        return code == 0 && output.Contains("http", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Registers every bootstrap address; returns the ones that were not registered before (to remove on restore).</summary>
    public IReadOnlyList<string> Register(DohProvider provider)
    {
        var added = new List<string>();
        foreach (var ip in provider.BootstrapAddresses)
        {
            if (IsRegistered(ip)) continue;
            var (code, output) = runner.Run("netsh.exe",
                ["dns", "add", "encryption", $"server={ip}", $"dohtemplate={provider.Template}", "autoupgrade=yes", "udpfallback=no"]);
            if (code != 0) throw new InvalidOperationException($"netsh could not register DoH for {ip}: {output.Trim()}");
            added.Add(ip.ToString());
        }

        _logger.LogInformation("Windows DoH registered for {Provider} ({Added} new)", provider.Id, added.Count);
        return added;
    }

    public void Unregister(IEnumerable<string> servers)
    {
        foreach (var s in servers)
        {
            if (!IPAddress.TryParse(s, out var ip)) continue;
            var (code, output) = runner.Run("netsh.exe", ["dns", "delete", "encryption", $"server={ip}"]);
            if (code != 0) _logger.LogWarning("netsh could not remove DoH for {Server}: {Output}", s, output.Trim());
        }
    }
}

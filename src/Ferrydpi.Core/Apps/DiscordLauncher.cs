using System.Diagnostics;
using System.Net;
using Ferrydpi.Core.Platform;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Apps;

/// <summary>A Discord desktop installation (Squirrel layout under %LocalAppData%).</summary>
public sealed record DiscordInstall(string Channel, string Folder, string ProcessName)
{
    public string UpdateExe => Path.Combine(Folder, "Update.exe");
}

/// <summary>
/// Starts Discord through the local ByeDPI proxy (Chromium's --proxy-server flag). Nothing system-wide
/// changes. Closing a running Discord first is the caller's job to confirm with the user.
/// </summary>
public sealed class DiscordLauncher
{
    private static readonly (string Channel, string Folder, string Process)[] Channels =
    [
        ("Stable", "Discord", "Discord"),
        ("PTB", "DiscordPTB", "DiscordPTB"),
        ("Canary", "DiscordCanary", "DiscordCanary"),
    ];

    private readonly string _localAppData;
    private readonly Func<string, bool> _fileExists;
    private readonly Func<IEnumerable<RunningProcess>> _processes;
    private readonly Func<int, bool> _stop;
    private readonly Func<ProcessStartInfo, bool> _start;
    private readonly ILogger _logger;

    public DiscordLauncher(
        ILogger<DiscordLauncher>? logger = null,
        string? localAppData = null,
        Func<string, bool>? fileExists = null,
        Func<IEnumerable<RunningProcess>>? processes = null,
        Func<int, bool>? stop = null,
        Func<ProcessStartInfo, bool>? start = null)
    {
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        _localAppData = localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _fileExists = fileExists ?? File.Exists;
        _processes = processes ?? ProcessList.Snapshot;
        _stop = stop ?? Stop;
        _start = start ?? (psi => Process.Start(psi) is not null);
    }

    public IReadOnlyList<DiscordInstall> FindInstalls() =>
        Channels
            .Select(c => new DiscordInstall(c.Channel, Path.Combine(_localAppData, c.Folder), c.Process))
            .Where(i => _fileExists(i.UpdateExe))
            .ToList();

    public IReadOnlyList<RunningProcess> Running(DiscordInstall install) =>
        _processes().Where(p => p.Name.Equals(install.ProcessName, StringComparison.OrdinalIgnoreCase)).ToList();

    /// <summary>Closes every process of this Discord channel. Call only after the user agreed.</summary>
    public bool CloseRunning(DiscordInstall install)
    {
        var ok = true;
        foreach (var p in Running(install)) ok &= _stop(p.Pid);
        return ok;
    }

    public static ProcessStartInfo StartInfo(DiscordInstall install, IPEndPoint proxy)
    {
        if (!IPAddress.IsLoopback(proxy.Address)) throw new ArgumentException("Proxy must be on loopback", nameof(proxy));
        var psi = new ProcessStartInfo(install.UpdateExe) { UseShellExecute = false, WorkingDirectory = install.Folder };
        psi.ArgumentList.Add("--processStart");
        psi.ArgumentList.Add(install.ProcessName + ".exe");
        psi.ArgumentList.Add("--process-start-args");
        psi.ArgumentList.Add($"--proxy-server=socks5://{proxy}");
        return psi;
    }

    public bool Launch(DiscordInstall install, IPEndPoint proxy)
    {
        try
        {
            var ok = _start(StartInfo(install, proxy));
            _logger.LogInformation("Started Discord {Channel} through the local proxy: {Ok}", install.Channel, ok);
            return ok;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _logger.LogWarning(ex, "Could not start Discord {Channel}", install.Channel);
            return false;
        }
    }

    private bool Stop(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            p.CloseMainWindow();
            if (!p.WaitForExit(3000)) p.Kill();
            return p.WaitForExit(3000);
        }
        catch (ArgumentException)
        {
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _logger.LogWarning(ex, "Could not close Discord process {Pid}", pid);
            return false;
        }
    }
}

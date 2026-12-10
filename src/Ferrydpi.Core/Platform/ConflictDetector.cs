using System.Diagnostics;

namespace Ferrydpi.Core.Platform;

public enum ConflictKind
{
    /// <summary>Another DPI bypass tool; packets would be modified twice. Blocks starting.</summary>
    OtherDpiTool,

    /// <summary>A winws that is not ours. Blocks starting.</summary>
    ForeignWinws,

    /// <summary>A VPN client; may route traffic around us. Warning only.</summary>
    Vpn,
}

public sealed record Conflict(string ProcessName, int ProcessId, ConflictKind Kind)
{
    public bool Blocks => Kind != ConflictKind.Vpn;
}

/// <summary>
/// Finds tools that clash with our engines. We only report them; Ferrydpi never kills other programs.
/// </summary>
public sealed class ConflictDetector
{
    private static readonly string[] DpiTools = ["goodbyedpi", "ciadpi", "byedpi", "spoofdpi", "greentunnel", "powertunnel", "zapret", "nodpi"];
    private static readonly string[] VpnClients = ["warp-svc", "openvpn", "openvpn-gui", "wireguard", "protonvpn", "protonvpnservice", "nordvpn", "nordvpn-service", "expressvpn", "windscribe", "hotspotshield", "psiphon3", "outline"];

    private readonly Func<IEnumerable<(string Name, int Pid)>> _processes;

    public ConflictDetector(Func<IEnumerable<(string Name, int Pid)>>? processes = null)
    {
        _processes = processes ?? ListProcesses;
    }

    /// <summary>True for process names of known DPI bypass tools (which also load WinDivert).</summary>
    public static bool IsDpiToolName(string processName)
    {
        var name = processName.ToLowerInvariant();
        return DpiTools.Any(t => name.StartsWith(t, StringComparison.Ordinal));
    }

    public IReadOnlyList<Conflict> Detect(IReadOnlySet<int> ownProcessIds)
    {
        var result = new List<Conflict>();
        foreach (var (rawName, pid) in _processes())
        {
            if (ownProcessIds.Contains(pid)) continue;
            var name = rawName.ToLowerInvariant();
            if (name == "winws") result.Add(new Conflict(rawName, pid, ConflictKind.ForeignWinws));
            else if (DpiTools.Any(t => name.StartsWith(t, StringComparison.Ordinal))) result.Add(new Conflict(rawName, pid, ConflictKind.OtherDpiTool));
            else if (VpnClients.Contains(name)) result.Add(new Conflict(rawName, pid, ConflictKind.Vpn));
        }

        return result;
    }

    private static IEnumerable<(string, int)> ListProcesses()
    {
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                yield return (p.ProcessName, p.Id);
            }
        }
    }
}

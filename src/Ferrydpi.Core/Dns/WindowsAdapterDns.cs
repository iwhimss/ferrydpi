using System.Net;
using System.Net.NetworkInformation;
using Microsoft.Win32;

namespace Ferrydpi.Core.Dns;

/// <summary>
/// Reads adapter DNS from the TCP/IP registry keys (NameServer empty = DHCP) and changes it with netsh by interface
/// index. An adapter that is gone at restore time gets its registry value written back directly.
/// </summary>
public sealed class WindowsAdapterDns(ICommandRunner runner) : IAdapterDns
{
    private const string V4Key = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\";
    private const string V6Key = @"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters\Interfaces\";

    private static readonly string[] VpnWords =
        ["vpn", "wireguard", "wintun", "tap-windows", "openvpn", "tailscale", "zerotier", "fortinet", "cisco anyconnect", "globalprotect", "hyper-v", "virtualbox", "vmware", "npcap", "loopback"];

    /// <summary>VPN and virtual adapters keep their own DNS (often set by the VPN on purpose).</summary>
    public static bool IsVpnOrVirtual(string name, string description, NetworkInterfaceType type) =>
        type is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp
        || VpnWords.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase) || description.Contains(w, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<string> EligibleAdapters() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && !IsVpnOrVirtual(n.Name, n.Description, n.NetworkInterfaceType))
            .Where(n => n.GetIPProperties().GatewayAddresses.Any(g => !g.Address.Equals(IPAddress.Any) && !g.Address.Equals(IPAddress.IPv6Any)))
            .Select(n => n.Id)
            .ToList();

    public AdapterDnsBackup Read(string interfaceId) => new()
    {
        InterfaceId = interfaceId,
        Ipv4 = ReadServers(V4Key, interfaceId),
        Ipv6 = ReadServers(V6Key, interfaceId),
    };

    public void Apply(string interfaceId, IReadOnlyList<string> ipv4, IReadOnlyList<string> ipv6)
    {
        var nic = Find(interfaceId) ?? throw new InvalidOperationException("adapter not found");
        var props = nic.GetIPProperties();
        if (nic.Supports(NetworkInterfaceComponent.IPv4)) Set("ipv4", props.GetIPv4Properties().Index, ipv4, required: true);
        if (nic.Supports(NetworkInterfaceComponent.IPv6))
        {
            // An adapter without IPv6 configured cannot take IPv6 DNS servers; IPv4 is what matters then.
            Set("ipv6", props.GetIPv6Properties().Index, ipv6, required: false);
        }
    }

    public void Restore(AdapterDnsBackup backup)
    {
        var nic = Find(backup.InterfaceId);
        if (nic is null)
        {
            WriteServers(V4Key, backup.InterfaceId, backup.Ipv4);
            WriteServers(V6Key, backup.InterfaceId, backup.Ipv6);
            return;
        }

        var props = nic.GetIPProperties();
        if (nic.Supports(NetworkInterfaceComponent.IPv4)) Set("ipv4", props.GetIPv4Properties().Index, backup.Ipv4, required: true);
        if (nic.Supports(NetworkInterfaceComponent.IPv6)) Set("ipv6", props.GetIPv6Properties().Index, backup.Ipv6, required: false);
    }

    /// <summary>Empty list = back to DHCP.</summary>
    internal static IReadOnlyList<IReadOnlyList<string>> Commands(string family, int index, IReadOnlyList<string> servers)
    {
        if (servers.Count == 0) return [["interface", family, "set", "dnsservers", $"name={index}", "source=dhcp"]];
        var list = new List<IReadOnlyList<string>>
        {
            new[] { "interface", family, "set", "dnsservers", $"name={index}", "source=static", $"address={servers[0]}", "register=primary", "validate=no" },
        };
        for (var i = 1; i < servers.Count; i++)
        {
            list.Add(["interface", family, "add", "dnsservers", $"name={index}", $"address={servers[i]}", $"index={i + 1}", "validate=no"]);
        }

        return list;
    }

    private void Set(string family, int index, IReadOnlyList<string> servers, bool required)
    {
        foreach (var s in servers)
        {
            if (!IPAddress.TryParse(s, out _)) throw new InvalidOperationException("bad DNS server in backup");
        }

        foreach (var args in Commands(family, index, servers))
        {
            var (code, output) = runner.Run("netsh.exe", args);
            if (code != 0 && required) throw new InvalidOperationException($"netsh {family} failed: {output.Trim()}");
            if (code != 0) return;
        }
    }

    private static NetworkInterface? Find(string id) =>
        NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase));

    private static List<string> ReadServers(string root, string id)
    {
        using var key = Registry.LocalMachine.OpenSubKey(root + id);
        var raw = key?.GetValue("NameServer") as string ?? string.Empty;
        return raw.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(s => IPAddress.TryParse(s, out _))
            .ToList();
    }

    private static void WriteServers(string root, string id, List<string> servers)
    {
        if (!Guid.TryParse(id, out _)) return;
        using var key = Registry.LocalMachine.OpenSubKey(root + id, writable: true);
        key?.SetValue("NameServer", string.Join(",", servers), RegistryValueKind.String);
    }
}

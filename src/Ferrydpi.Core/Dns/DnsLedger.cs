using Ferrydpi.Core.Common;

namespace Ferrydpi.Core.Dns;

/// <summary>DNS servers an adapter had before Ferrydpi changed them. Empty list = the adapter used DHCP.</summary>
public sealed class AdapterDnsBackup
{
    public string InterfaceId { get; set; } = string.Empty;

    public List<string> Ipv4 { get; set; } = new();

    public List<string> Ipv6 { get; set; } = new();
}

/// <summary>
/// Everything Ferrydpi changed in DNS, written BEFORE each change (state/dns-ledger.json). If the app dies with
/// protection on, the next start (or repair / uninstall) restores from it, so the machine never stays pointed
/// at a forwarder that is not running.
/// </summary>
public sealed class DnsLedgerState
{
    public string Mode { get; set; } = string.Empty; // "native" or "forwarder"

    public string ProviderId { get; set; } = string.Empty;

    public List<AdapterDnsBackup> Adapters { get; set; } = new();

    /// <summary>Windows DoH registrations Ferrydpi added (removed on restore).</summary>
    public List<string> AddedDohServers { get; set; } = new();

    public DateTimeOffset ChangedAt { get; set; }
}

public sealed class DnsLedger(string path)
{
    private readonly object _gate = new();

    public string FilePath { get; } = path;

    public DnsLedgerState? Read()
    {
        lock (_gate) return File.Exists(FilePath) ? AtomicFile.ReadJson<DnsLedgerState>(FilePath) : null;
    }

    public bool HasPendingChanges => Read() is { } s && (s.Adapters.Count > 0 || s.AddedDohServers.Count > 0);

    /// <summary>Applies <paramref name="change"/> to the stored state (created if missing) and saves it atomically.</summary>
    public DnsLedgerState Update(Action<DnsLedgerState> change)
    {
        lock (_gate)
        {
            var state = (File.Exists(FilePath) ? AtomicFile.ReadJson<DnsLedgerState>(FilePath) : null) ?? new DnsLedgerState();
            change(state);
            state.ChangedAt = DateTimeOffset.Now;
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            AtomicFile.WriteJson(FilePath, state);
            return state;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }
    }
}

/// <summary>Adapter DNS settings. <see cref="WindowsAdapterDns"/> on the real machine.</summary>
public interface IAdapterDns
{
    /// <summary>Connected physical adapters (Wi-Fi, Ethernet) that DNS protection should cover. VPN and virtual adapters are left out.</summary>
    IReadOnlyList<string> EligibleAdapters();

    AdapterDnsBackup Read(string interfaceId);

    void Apply(string interfaceId, IReadOnlyList<string> ipv4, IReadOnlyList<string> ipv6);

    void Restore(AdapterDnsBackup backup);
}

/// <summary>Undoes everything in the ledger. Each step is independent: one adapter failing does not block the others.</summary>
public static class DnsRestore
{
    public static IReadOnlyList<string> Run(DnsLedger ledger, IAdapterDns adapters, Win11NativeDoh? native)
    {
        var state = ledger.Read();
        if (state is null) return [];
        var failed = new List<string>();
        foreach (var backup in state.Adapters.ToList())
        {
            try
            {
                adapters.Restore(backup);
                ledger.Update(s => s.Adapters.RemoveAll(a => a.InterfaceId == backup.InterfaceId));
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                failed.Add(backup.InterfaceId);
            }
        }

        if (native is not null && state.AddedDohServers.Count > 0)
        {
            native.Unregister(state.AddedDohServers);
            ledger.Update(s => s.AddedDohServers.Clear());
        }

        if (failed.Count == 0) ledger.Clear();
        return failed;
    }
}

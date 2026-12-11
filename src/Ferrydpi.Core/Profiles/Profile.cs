namespace Ferrydpi.Core.Profiles;

public sealed class LocalizedText
{
    public string Tr { get; set; } = string.Empty;
    public string En { get; set; } = string.Empty;

    public string For(string language) => language == "tr" && Tr.Length > 0 ? Tr : En;
}

/// <summary>Which traffic belongs to a service and how to test that it works.</summary>
public sealed class Profile
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string Id { get; set; } = string.Empty;
    public LocalizedText Name { get; set; } = new();
    public bool BuiltIn { get; set; }

    /// <summary>Domains; subdomains match automatically (winws hostlist semantics).</summary>
    public List<string> Hosts { get; set; } = new();

    /// <summary>Optional CIDR ranges (e.g. voice servers).</summary>
    public List<string> Ipsets { get; set; } = new();

    public ProfileTraffic Traffic { get; set; } = new();
    public ProfileTests Tests { get; set; } = new();

    public ProfileOptions Options { get; set; } = new();
}

public sealed class ProfileTraffic
{
    public List<int> TcpPorts { get; set; } = new() { 80, 443 };
    public List<int> QuicPorts { get; set; } = new() { 443 };
    public VoiceTraffic? Voice { get; set; }
}

/// <summary>UDP voice traffic identified by port range plus winws L7 protocol detection.</summary>
public sealed class VoiceTraffic
{
    public string Ports { get; set; } = "50000-65535";
    public List<string> L7 { get; set; } = new() { "discord", "stun" };
}

public sealed class ProfileTests
{
    /// <summary>Hosts for the TCP + TLS handshake probe.</summary>
    public List<string> TlsHosts { get; set; } = new();

    /// <summary>HTTPS URL that must return 200.</summary>
    public string? HttpsUrl { get; set; }

    /// <summary>Substring expected in the HTTPS body (sanity check against block pages).</summary>
    public string? HttpsExpect { get; set; }

    /// <summary>WebSocket URL whose first message must arrive without logging in.</summary>
    public string? GatewayUrl { get; set; }

    public bool HasVoice { get; set; }
}

/// <summary><paramref name="Host"/> of <paramref name="Loser"/> is already handled by the earlier profile <paramref name="Winner"/>.</summary>
public sealed record HostConflict(string Host, string Winner, string Loser);

public sealed class ProfileOptions
{
    /// <summary>The profile needs a driver-level engine (zapret). The client cannot use a SOCKS proxy, so safe mode cannot help it.</summary>
    public bool RequiresZapret { get; set; }
}

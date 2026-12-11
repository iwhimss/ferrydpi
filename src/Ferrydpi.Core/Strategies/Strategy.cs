using Ferrydpi.Core.Profiles;

namespace Ferrydpi.Core.Strategies;

/// <summary>The kind of traffic a strategy handles (JSON: tcpTls, udpQuic, udpVoice). A full setup combines one strategy per protocol.</summary>
public enum StrategyProtocol
{
    TcpTls,
    UdpQuic,
    UdpVoice,
}

public sealed class Strategy
{
    /// <summary>Stable id, never reused for different arguments (e.g. "tcp-multisplit-1-v1").</summary>
    public string Id { get; set; } = string.Empty;

    public string Engine { get; set; } = "zapret";

    public StrategyProtocol Protocol { get; set; }

    /// <summary>Engine arguments for this protocol section. No filters or file paths: the builder adds those.</summary>
    public List<string> Args { get; set; } = new();

    /// <summary>Lightness score; lower means less interference and less CPU. Finder tries cheaper first.</summary>
    public int Cost { get; set; }

    /// <summary>Operator tags (e.g. "ttnet", "superonline") where this strategy is known to work.</summary>
    public List<string> Tags { get; set; } = new();

    public string? MinAppVersion { get; set; }

    public bool Deprecated { get; set; }

    /// <summary>
    /// Profiles this strategy is meant for (empty: every profile). Optional field, so lists that use it keep
    /// schema 1 and older apps simply ignore it.
    /// </summary>
    public List<string> Profiles { get; set; } = new();

    public bool AppliesTo(string profileId) => Profiles.Count == 0 || Profiles.Contains(profileId, StringComparer.Ordinal);

    public LocalizedText? Name { get; set; }

    public string? Notes { get; set; }

    public override string ToString() => $"{Id} ({Protocol}, cost {Cost})";
}

public sealed class StrategyListEnvelope
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; }
    public int ListVersion { get; set; }
    public DateTimeOffset PublishedAt { get; set; }
    public string? MinAppVersion { get; set; }
    public List<Strategy> Strategies { get; set; } = new();
}

/// <summary>The strategies chosen for one profile: at most one per protocol.</summary>
public sealed record StrategySet(Strategy? Tcp, Strategy? Quic, Strategy? Voice)
{
    public IEnumerable<Strategy> All => new[] { Tcp, Quic, Voice }.Where(s => s is not null)!;

    public IReadOnlyList<string> Ids => All.Select(s => s.Id).ToList();

    public bool IsEmpty => Tcp is null && Quic is null && Voice is null;
}

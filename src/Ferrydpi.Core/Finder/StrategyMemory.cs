using Ferrydpi.Core.Common;

namespace Ferrydpi.Core.Finder;

public sealed class MemoryEntry
{
    public string StrategyId { get; set; } = string.Empty;
    public bool LastPassed { get; set; }
    public DateTimeOffset LastTried { get; set; }
    public int Successes { get; set; }
    public int Failures { get; set; }

    /// <summary>For voice: the user's own answer in Discord (null = never asked).</summary>
    public bool? UserConfirmed { get; set; }
}

/// <summary>
/// What worked on which network, keyed by ASN ("unknown" when ASN lookup is off).
/// Stored in state/strategy-memory.json; contains no IP addresses.
/// </summary>
public sealed class StrategyMemory
{
    public const string UnknownAsn = "unknown";
    private const int MaxEntriesPerAsn = 64;

    private readonly string _path;
    private readonly object _gate = new();
    private Dictionary<string, List<MemoryEntry>> _data;

    /// <summary>Profile whose results were stored under the bare ASN key before v0.5.</summary>
    public const string LegacyProfile = "discord";

    public StrategyMemory(string path)
    {
        _path = path;
        _data = AtomicFile.ReadJson<Dictionary<string, List<MemoryEntry>>>(path) ?? new();
        Migrate();
    }

    public void Record(string? asn, string strategyId, bool passed, string profile = LegacyProfile)
    {
        lock (_gate)
        {
            var e = Entry(asn, profile, strategyId);
            e.LastPassed = passed;
            e.LastTried = DateTimeOffset.UtcNow;
            if (passed) e.Successes++;
            else e.Failures++;
            Save();
        }
    }

    public void RecordUserConfirmation(string? asn, string strategyId, bool works, string profile = LegacyProfile)
    {
        lock (_gate)
        {
            var e = Entry(asn, profile, strategyId);
            e.UserConfirmed = works;
            e.LastTried = DateTimeOffset.UtcNow;
            Save();
        }
    }

    public MemoryEntry? Get(string? asn, string strategyId, string profile = LegacyProfile)
    {
        lock (_gate)
        {
            return _data.TryGetValue(Key(asn, profile), out var list) ? list.FirstOrDefault(e => e.StrategyId == strategyId) : null;
        }
    }

    public IReadOnlyList<MemoryEntry> For(string? asn, string profile = LegacyProfile)
    {
        lock (_gate)
        {
            return _data.TryGetValue(Key(asn, profile), out var list) ? list.ToList() : [];
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _data = new();
            Save();
        }
    }

    /// <summary>"AS9121|discord": what works differs per network and per service.</summary>
    internal static string Key(string? asn, string profile) => $"{(string.IsNullOrWhiteSpace(asn) ? UnknownAsn : asn)}|{profile}";

    /// <summary>v0.4 and older stored Discord results under the bare ASN.</summary>
    private void Migrate()
    {
        var legacy = _data.Keys.Where(k => !k.Contains('|', StringComparison.Ordinal)).ToList();
        if (legacy.Count == 0) return;
        foreach (var key in legacy)
        {
            var target = $"{key}|{LegacyProfile}";
            if (!_data.ContainsKey(target)) _data[target] = _data[key];
            _data.Remove(key);
        }

        try
        {
            Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Read-only for now; the next write saves the new keys.
        }
    }

    private MemoryEntry Entry(string? asn, string profile, string strategyId)
    {
        var key = Key(asn, profile);
        if (!_data.TryGetValue(key, out var list))
        {
            list = new List<MemoryEntry>();
            _data[key] = list;
        }

        var e = list.FirstOrDefault(x => x.StrategyId == strategyId);
        if (e is null)
        {
            e = new MemoryEntry { StrategyId = strategyId };
            list.Add(e);
            if (list.Count > MaxEntriesPerAsn)
            {
                list.Remove(list.MinBy(x => x.LastTried)!);
            }
        }

        return e;
    }

    private void Save() => AtomicFile.WriteJson(_path, _data);
}

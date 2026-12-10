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

    public StrategyMemory(string path)
    {
        _path = path;
        _data = AtomicFile.ReadJson<Dictionary<string, List<MemoryEntry>>>(path) ?? new();
    }

    public void Record(string? asn, string strategyId, bool passed)
    {
        lock (_gate)
        {
            var e = Entry(asn, strategyId);
            e.LastPassed = passed;
            e.LastTried = DateTimeOffset.UtcNow;
            if (passed) e.Successes++;
            else e.Failures++;
            Save();
        }
    }

    public void RecordUserConfirmation(string? asn, string strategyId, bool works)
    {
        lock (_gate)
        {
            var e = Entry(asn, strategyId);
            e.UserConfirmed = works;
            e.LastTried = DateTimeOffset.UtcNow;
            Save();
        }
    }

    public MemoryEntry? Get(string? asn, string strategyId)
    {
        lock (_gate)
        {
            return _data.TryGetValue(Key(asn), out var list) ? list.FirstOrDefault(e => e.StrategyId == strategyId) : null;
        }
    }

    public IReadOnlyList<MemoryEntry> For(string? asn)
    {
        lock (_gate)
        {
            return _data.TryGetValue(Key(asn), out var list) ? list.ToList() : [];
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

    private static string Key(string? asn) => string.IsNullOrWhiteSpace(asn) ? UnknownAsn : asn;

    private MemoryEntry Entry(string? asn, string strategyId)
    {
        if (!_data.TryGetValue(Key(asn), out var list))
        {
            list = new List<MemoryEntry>();
            _data[Key(asn)] = list;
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

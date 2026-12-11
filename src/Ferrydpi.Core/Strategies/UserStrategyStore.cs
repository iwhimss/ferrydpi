using System.Text.Json;
using Ferrydpi.Core.Common;
using Ferrydpi.Core.Engines.ByeDpi;
using Ferrydpi.Core.Engines.Zapret;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Strategies;

/// <summary>
/// The user's own strategies (advanced mode) in state/user-strategies.json, same schema as the catalog.
/// Every entry passes the engine allow-list on load, save and import. Ids always start with "user-".
/// </summary>
public sealed class UserStrategyStore
{
    public const string IdPrefix = "user-";
    public const string FileExtension = ".ferrystrategy";
    public const int MaxStrategies = 100;

    private readonly string _path;
    private readonly ILogger _logger;
    private readonly object _lock = new();
    private List<Strategy> _strategies = new();

    public UserStrategyStore(string path, ILogger<UserStrategyStore>? logger = null)
    {
        _path = path;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        Reload();
    }

    public event EventHandler? Changed;

    public IReadOnlyList<Strategy> All
    {
        get
        {
            lock (_lock) return _strategies.ToList();
        }
    }

    /// <summary>Re-reads the file (the service may have written it).</summary>
    public void Reload()
    {
        List<Strategy> list = new();
        try
        {
            if (File.Exists(_path)) list = ParseList(File.ReadAllText(_path)).Where(s => s.Id.StartsWith(IdPrefix, StringComparison.Ordinal)).Take(MaxStrategies).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            _logger.LogWarning("User strategies not loaded: {Reason}", ex.Message);
        }

        lock (_lock) _strategies = list;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Validates and stores a strategy under a new id; returns it, or null when rejected.</summary>
    public Strategy? Add(Strategy strategy)
    {
        var copy = new Strategy
        {
            Engine = strategy.Engine,
            Protocol = strategy.Protocol,
            Args = strategy.Args.ToList(),
            Cost = Math.Clamp(strategy.Cost, 0, 100),
            Profiles = strategy.Profiles.Where(Profiles.ProfileStore.IsValidId).ToList(),
            Name = strategy.Name is { } n ? new Profiles.LocalizedText { En = Trim(n.En), Tr = Trim(n.Tr) } : null,
            Tags = ["user"],
        };
        if (!IsValid(copy, out var reason))
        {
            _logger.LogInformation("User strategy rejected: {Reason}", reason);
            return null;
        }

        lock (_lock)
        {
            if (_strategies.Count >= MaxStrategies) return null;
            var existing = _strategies.FirstOrDefault(s => s.Engine == copy.Engine && s.Protocol == copy.Protocol && s.Args.SequenceEqual(copy.Args));
            if (existing is not null) return existing;
            var next = 1;
            while (_strategies.Any(s => s.Id == $"{IdPrefix}{next}")) next++;
            copy.Id = $"{IdPrefix}{next}";
            _strategies.Add(copy);
            Save();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return copy;
    }

    public bool Remove(string id)
    {
        lock (_lock)
        {
            if (_strategies.RemoveAll(s => s.Id == id) == 0) return false;
            Save();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>A shareable .ferrystrategy document: one strategy, without the local id.</summary>
    public static string Export(Strategy strategy, string? asn = null)
    {
        var shared = new Strategy { Id = "shared", Engine = strategy.Engine, Protocol = strategy.Protocol, Args = strategy.Args.ToList(), Cost = strategy.Cost, Name = strategy.Name };
        var envelope = new StrategyListEnvelope { SchemaVersion = StrategyListEnvelope.CurrentSchemaVersion, PublishedAt = DateTimeOffset.UtcNow, Strategies = [shared] };
        var node = JsonSerializer.SerializeToNode(envelope, AtomicFile.JsonOptions)!.AsObject();
        if (asn is not null) node["testedOn"] = "AS" + asn.TrimStart('A', 'S'); // operator only, never the user's IP
        return node.ToJsonString(AtomicFile.JsonOptions);
    }

    /// <summary>Reads a .ferrystrategy (or any list with the same schema); every entry is validated and gets a new id.</summary>
    public IReadOnlyList<Strategy> Import(string json)
    {
        if (json.Length > 64 * 1024) throw new InvalidDataException("file too large");
        var added = new List<Strategy>();
        foreach (var s in ParseList(json).Take(20))
        {
            if (Add(s) is { } stored) added.Add(stored);
        }

        return added;
    }

    internal static bool IsValid(Strategy s, out string reason)
    {
        try
        {
            if (s.Engine == ZapretEngine.EngineId) WinwsArgumentBuilder.Validated(s, s.Protocol);
            else if (s.Engine == ByeDpiEngine.EngineId) ByeDpiArgumentBuilder.Validated(s);
            else throw new StrategyValidationException($"unknown engine {s.Engine}");
            reason = string.Empty;
            return true;
        }
        catch (StrategyValidationException ex)
        {
            reason = ex.Message;
            return false;
        }
    }

    private static List<Strategy> ParseList(string json)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        var root = doc.RootElement;
        if (!root.TryGetProperty("schemaVersion", out var sv) || sv.ValueKind != JsonValueKind.Number || sv.GetInt32() != StrategyListEnvelope.CurrentSchemaVersion)
        {
            throw new InvalidDataException("unsupported schema");
        }

        if (!root.TryGetProperty("strategies", out var items) || items.ValueKind != JsonValueKind.Array) throw new InvalidDataException("no strategies");
        var list = new List<Strategy>();
        foreach (var item in items.EnumerateArray())
        {
            try
            {
                if (item.Deserialize<Strategy>(AtomicFile.JsonOptions) is { } s && IsValid(s, out _)) list.Add(s);
            }
            catch (JsonException)
            {
                // skip broken entries
            }
        }

        return list;
    }

    private void Save()
    {
        var envelope = new StrategyListEnvelope { SchemaVersion = StrategyListEnvelope.CurrentSchemaVersion, PublishedAt = DateTimeOffset.UtcNow, Strategies = _strategies };
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        AtomicFile.WriteJson(_path, envelope);
    }

    private static string Trim(string? s) => s is null ? string.Empty : (s.Length > 60 ? s[..60] : s).Trim();
}

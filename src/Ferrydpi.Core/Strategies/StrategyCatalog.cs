using System.Text.Json;
using Ferrydpi.Core.Common;
using Ferrydpi.Core.Engines.ByeDpi;
using Ferrydpi.Core.Engines.Zapret;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Strategies;

/// <summary>
/// The strategy list. Built-in list is embedded at build time; a newer verified remote list may replace it (v0.2).
/// A broken entry is skipped and logged; it never takes the whole list down.
/// </summary>
public sealed class StrategyCatalog
{
    private readonly ILogger _logger;
    private readonly Version _appVersion;
    private List<Strategy> _strategies = new();

    public StrategyCatalog(ILogger<StrategyCatalog>? logger = null, Version? appVersion = null)
    {
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        _appVersion = appVersion ?? typeof(StrategyCatalog).Assembly.GetName().Version ?? new Version(0, 0);
        Load(ReadEmbedded(), "built-in");
    }

    public event EventHandler? Changed;

    public int ListVersion { get; private set; }

    public string Source { get; private set; } = "built-in";

    private IReadOnlyList<Strategy> _user = [];

    public IReadOnlyList<Strategy> All => _strategies;

    /// <summary>The user's own strategies (advanced mode); always resolvable, searched only when <see cref="SearchUserStrategies"/>.</summary>
    public IReadOnlyList<Strategy> User => _user;

    public bool SearchUserStrategies { get; set; }

    public Strategy? Find(string id) => _strategies.FirstOrDefault(s => s.Id == id) ?? _user.FirstOrDefault(s => s.Id == id);

    public void SetUserStrategies(IReadOnlyList<Strategy> strategies)
    {
        _user = strategies.Where(s => s.Id.StartsWith(UserStrategyStore.IdPrefix, StringComparison.Ordinal)).ToList();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Candidates for one engine + protocol, cheapest first (the user's own first when searched).</summary>
    public IReadOnlyList<Strategy> For(string engine, StrategyProtocol protocol)
    {
        var list = _strategies.Where(s => s.Engine == engine && s.Protocol == protocol && !s.Deprecated)
            .OrderBy(s => s.Cost).ThenBy(s => s.Id, StringComparer.Ordinal);
        if (!SearchUserStrategies) return list.ToList();
        return _user.Where(s => s.Engine == engine && s.Protocol == protocol).Concat(list).ToList();
    }

    /// <summary>Parses and validates a list; returns the accepted strategies (skipping bad entries).</summary>
    public List<Strategy> Parse(string json, out int listVersion)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        var root = doc.RootElement;
        var schema = root.TryGetProperty("schemaVersion", out var sv) ? sv.GetInt32() : 0;
        if (schema != StrategyListEnvelope.CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Unsupported strategy list schema {schema}");
        }

        listVersion = root.TryGetProperty("listVersion", out var lv) ? lv.GetInt32() : 0;
        var accepted = new List<Strategy>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in root.GetProperty("strategies").EnumerateArray())
        {
            Strategy? strategy;
            try
            {
                strategy = element.Deserialize<Strategy>(AtomicFile.JsonOptions);
                if (strategy is null || string.IsNullOrWhiteSpace(strategy.Id)) throw new InvalidDataException("missing id");
                if (!seen.Add(strategy.Id)) throw new InvalidDataException($"duplicate id {strategy.Id}");
                if (strategy.Engine == ZapretEngine.EngineId) WinwsArgumentBuilder.Validated(strategy, strategy.Protocol);
                else if (strategy.Engine == ByeDpiEngine.EngineId) ByeDpiArgumentBuilder.Validated(strategy);
                else throw new InvalidDataException($"unknown engine {strategy.Engine}");
                if (strategy.Profiles.Any(p => !Profiles.ProfileStore.IsValidId(p))) throw new InvalidDataException($"{strategy.Id}: bad profile id");
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException or StrategyValidationException)
            {
                _logger.LogWarning("Skipping strategy entry: {Reason}", ex.Message);
                continue;
            }

            if (strategy.MinAppVersion is { } min && Version.TryParse(min, out var minVersion) && minVersion > _appVersion)
            {
                _logger.LogInformation("Skipping {Id}: needs app {Min}", strategy.Id, min);
                continue;
            }

            accepted.Add(strategy);
        }

        return accepted;
    }

    /// <summary>
    /// Loads a verified list only if it is newer than the current one (no rollback to an older signed
    /// list) and the app is new enough for it. Returns a reason when it is not loaded.
    /// </summary>
    public string? TryLoadNewer(string json, string source)
    {
        try
        {
            using (var doc = JsonDocument.Parse(json))
            {
                if (doc.RootElement.TryGetProperty("minAppVersion", out var min) && Version.TryParse(min.GetString(), out var minVersion) && minVersion > _appVersion)
                {
                    return $"list needs app {minVersion}";
                }
            }

            var list = Parse(json, out var version);
            if (version <= ListVersion) return $"list v{version} is not newer than v{ListVersion}";
            if (list.Count == 0) return "list has no usable strategies";
            Apply(list, version, source);
            return null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException)
        {
            return "invalid list: " + ex.Message;
        }
    }

    /// <summary>Replaces the list. Used for the built-in list.</summary>
    public void Load(string json, string source)
    {
        var list = Parse(json, out var version);
        Apply(list, version, source);
    }

    private void Apply(List<Strategy> list, int version, string source)
    {
        _strategies = list;
        ListVersion = version;
        Source = source;
        _logger.LogInformation("Strategy list {Source} v{Version}: {Count} strategies", source, version, list.Count);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal static string ReadEmbedded()
    {
        using var stream = typeof(StrategyCatalog).Assembly.GetManifestResourceStream("Ferrydpi.Core.strategies.json")
                           ?? throw new InvalidOperationException("strategies.json is not embedded.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

using System.Security.Cryptography;
using System.Text.Json;
using Ferrydpi.Core.Common;

namespace Ferrydpi.Core.Engines;

public enum IntegrityProblem { Missing, HashMismatch, Unreadable }

public sealed record IntegrityIssue(string RelativePath, IntegrityProblem Problem);

public sealed record IntegrityResult(string EngineId, string Version, IReadOnlyList<IntegrityIssue> Issues)
{
    public bool IsOk => Issues.Count == 0;

    /// <summary>Unreadable files usually mean antivirus quarantine or a lock.</summary>
    public bool LooksLikeAntivirus => Issues.Any(i => i.Problem is IntegrityProblem.Unreadable or IntegrityProblem.Missing);
}

/// <summary>
/// Verifies engine binaries against the SHA256 values pinned in deps.lock.json (embedded at build time).
/// An engine is never started when this check fails.
/// </summary>
public sealed class EngineIntegrity
{
    private readonly string _enginesDirectory;
    private readonly IReadOnlyList<LockedEngine> _engines;
    private readonly Dictionary<string, IntegrityResult> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    public EngineIntegrity(string enginesDirectory, IReadOnlyList<LockedEngine>? engines = null)
    {
        _enginesDirectory = enginesDirectory;
        _engines = engines ?? LoadEmbeddedLock();
    }

    public IReadOnlyList<LockedEngine> Engines => _engines;

    public LockedEngine? Find(string engineId) =>
        _engines.FirstOrDefault(e => e.Id.Equals(engineId, StringComparison.OrdinalIgnoreCase));

    public string PathOf(string relative) => Path.Combine(_enginesDirectory, relative.Replace('/', '\\'));

    /// <summary>Checks one engine. Successful results are cached for the process lifetime.</summary>
    public IntegrityResult Verify(string engineId, bool force = false)
    {
        lock (_gate)
        {
            if (!force && _cache.TryGetValue(engineId, out var cached) && cached.IsOk)
            {
                return cached;
            }
        }

        var engine = Find(engineId) ?? throw new ArgumentException($"Unknown engine '{engineId}'", nameof(engineId));
        var issues = new List<IntegrityIssue>();
        foreach (var file in engine.Files)
        {
            var path = PathOf(file.To);
            if (!File.Exists(path))
            {
                issues.Add(new IntegrityIssue(file.To, IntegrityProblem.Missing));
                continue;
            }

            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                var hash = Convert.ToHexString(SHA256.HashData(stream));
                if (!hash.Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add(new IntegrityIssue(file.To, IntegrityProblem.HashMismatch));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                issues.Add(new IntegrityIssue(file.To, IntegrityProblem.Unreadable));
            }
        }

        var result = new IntegrityResult(engine.Id, engine.Version, issues);
        lock (_gate)
        {
            _cache[engineId] = result;
        }

        return result;
    }

    internal static IReadOnlyList<LockedEngine> LoadEmbeddedLock()
    {
        using var stream = typeof(EngineIntegrity).Assembly.GetManifestResourceStream("Ferrydpi.Core.deps.lock.json")
                           ?? throw new InvalidOperationException("deps.lock.json is not embedded.");
        var doc = JsonSerializer.Deserialize<LockFile>(stream, AtomicFile.JsonOptions)
                  ?? throw new InvalidOperationException("deps.lock.json is empty.");
        return doc.Engines;
    }

    private sealed class LockFile
    {
        public List<LockedEngine> Engines { get; set; } = new();
    }
}

public sealed class LockedEngine
{
    public string Id { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string License { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public List<LockedFile> Files { get; set; } = new();
}

public sealed class LockedFile
{
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
}

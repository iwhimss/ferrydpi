using System.Text.Json;
using Ferrydpi.Core.Common;

namespace Ferrydpi.Core.Profiles;

/// <summary>Built-in profiles (embedded). Custom profiles join in v0.5 phase 2.</summary>
public sealed partial class ProfileStore
{
    /// <summary>Profile ids end up in file names and engine arguments: lower-case letters, digits and dashes only.</summary>
    public static bool IsValidId(string id) => IdPattern().IsMatch(id);

    [System.Text.RegularExpressions.GeneratedRegex("^[a-z0-9][a-z0-9-]{0,31}$")]
    private static partial System.Text.RegularExpressions.Regex IdPattern();

    /// <summary>
    /// Hosts claimed by more than one of the given profiles (exact or as a subdomain). winws uses the first matching
    /// section, so the earlier profile wins; the UI warns about the later one.
    /// </summary>
    public static IReadOnlyList<HostConflict> Conflicts(IReadOnlyList<Profile> enabledInOrder)
    {
        var conflicts = new List<HostConflict>();
        for (var i = 0; i < enabledInOrder.Count; i++)
        {
            for (var j = i + 1; j < enabledInOrder.Count; j++)
            {
                foreach (var host in enabledInOrder[j].Hosts.Select(Norm))
                {
                    var winner = enabledInOrder[i].Hosts.Select(Norm).FirstOrDefault(h => host == h || host.EndsWith("." + h, StringComparison.Ordinal));
                    if (winner is not null) conflicts.Add(new HostConflict(host, enabledInOrder[i].Id, enabledInOrder[j].Id));
                }
            }
        }

        return conflicts;

        static string Norm(string h) => h.Trim().ToLowerInvariant();
    }

    private const string Prefix = "Ferrydpi.Core.profiles.";
    public const string CustomPrefix = "custom-";
    private readonly List<Profile> _builtIn;
    private readonly string? _userDirectory;
    private readonly object _gate = new();
    private List<Profile> _profiles;

    /// <param name="userDirectory">Folder for profiles the user creates or imports (one JSON file each).</param>
    public ProfileStore(string? userDirectory = null)
    {
        _builtIn = LoadEmbedded().ToList();
        _userDirectory = userDirectory;
        _profiles = Load();
    }

    public IReadOnlyList<Profile> All
    {
        get
        {
            lock (_gate) return _profiles;
        }
    }

    public event EventHandler? Changed;

    public Profile? Find(string id) => All.FirstOrDefault(p => p.Id == id);

    /// <summary>Re-reads the user folder (the other process may have changed it).</summary>
    public void Reload()
    {
        lock (_gate) _profiles = Load();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Builds a user profile from checked lists. Traffic and tests are fixed by the app: web ports plus QUIC, and the
    /// first domains as TLS/HTTPS test targets. Nothing in it comes from outside as engine syntax.
    /// </summary>
    public static Profile CreateCustom(string? id, LocalizedText name, IReadOnlyList<string> hosts, IReadOnlyList<string> ipsets)
    {
        id ??= CustomPrefix + Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
        if (!IsValidId(id) || !id.StartsWith(CustomPrefix, StringComparison.Ordinal)) throw new ArgumentException("bad custom profile id");
        var targets = hosts.Take(3).ToList();
        return new Profile
        {
            Id = id,
            Name = name,
            Hosts = hosts.ToList(),
            Ipsets = ipsets.ToList(),
            Traffic = new ProfileTraffic(),
            Tests = new ProfileTests
            {
                TlsHosts = targets,
                HttpsUrl = targets.Count > 0 ? $"https://{targets[0]}/" : null,
            },
        };
    }

    public void SaveCustom(Profile profile)
    {
        if (_userDirectory is null || profile.BuiltIn || !profile.Id.StartsWith(CustomPrefix, StringComparison.Ordinal) || !IsValidId(profile.Id))
        {
            throw new InvalidOperationException("Only custom profiles can be saved");
        }

        Directory.CreateDirectory(_userDirectory);
        AtomicFile.WriteJson(Path.Combine(_userDirectory, profile.Id + ".json"), profile);
        Reload();
    }

    public void DeleteCustom(string id)
    {
        if (_userDirectory is null || !id.StartsWith(CustomPrefix, StringComparison.Ordinal) || !IsValidId(id)) return;
        var path = Path.Combine(_userDirectory, id + ".json");
        if (File.Exists(path)) File.Delete(path);
        Reload();
    }

    private List<Profile> Load()
    {
        var list = new List<Profile>(_builtIn);
        if (_userDirectory is null || !Directory.Exists(_userDirectory)) return list;
        foreach (var file in Directory.EnumerateFiles(_userDirectory, CustomPrefix + "*.json").Order(StringComparer.Ordinal))
        {
            try
            {
                var stored = AtomicFile.ReadJson<Profile>(file);
                if (stored is null || !IsValidId(stored.Id) || !stored.Id.StartsWith(CustomPrefix, StringComparison.Ordinal)) continue;
                // Re-check what is on disk and rebuild the rest, so an edited file cannot add engine settings.
                var hosts = EntryValidator.Hosts(string.Join('\n', stored.Hosts)).Valid;
                var ipsets = EntryValidator.Cidrs(string.Join('\n', stored.Ipsets)).Valid;
                if (hosts.Count == 0 && ipsets.Count == 0) continue;
                list.Add(CreateCustom(stored.Id, stored.Name, hosts, ipsets));
            }
            catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or UnauthorizedAccessException or ArgumentException)
            {
                // A broken user file is skipped; built-in profiles always load.
            }
        }

        return list;
    }

    public Profile Get(string id) => Find(id) ?? throw new KeyNotFoundException($"Profile '{id}' not found");

    internal static IEnumerable<Profile> LoadEmbedded()
    {
        var assembly = typeof(ProfileStore).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)).Order())
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            var profile = JsonSerializer.Deserialize<Profile>(stream, AtomicFile.JsonOptions)
                          ?? throw new InvalidDataException($"Empty profile {name}");
            if (profile.SchemaVersion != Profile.CurrentSchemaVersion) throw new InvalidDataException($"Profile {name}: schema {profile.SchemaVersion}");
            if (!IsValidId(profile.Id)) throw new InvalidDataException($"Profile {name}: bad id");
            profile.BuiltIn = true;
            yield return profile;
        }
    }
}

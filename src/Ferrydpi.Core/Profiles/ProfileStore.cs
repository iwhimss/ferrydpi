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
    private readonly List<Profile> _profiles;

    public ProfileStore()
    {
        _profiles = LoadEmbedded().ToList();
    }

    public IReadOnlyList<Profile> All => _profiles;

    public Profile? Find(string id) => _profiles.FirstOrDefault(p => p.Id == id);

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

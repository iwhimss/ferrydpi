using System.Text.Json;
using Ferrydpi.Core.Common;

namespace Ferrydpi.Core.Profiles;

/// <summary>Built-in profiles (embedded). Custom profiles join in v0.5.</summary>
public sealed class ProfileStore
{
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
            profile.BuiltIn = true;
            yield return profile;
        }
    }
}

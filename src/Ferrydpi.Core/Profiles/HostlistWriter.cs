using System.Text;
using Ferrydpi.Core.Common;
using Ferrydpi.Core.Engines.Zapret;

namespace Ferrydpi.Core.Profiles;

/// <summary>Writes winws hostlist / ipset files for a profile. Unchanged files are not rewritten.</summary>
public sealed class HostlistWriter(string directory)
{
    public ProfileFiles Write(Profile profile)
    {
        var hostlist = profile.Hosts.Count > 0 ? WriteIfChanged($"{profile.Id}.txt", Normalize(profile.Hosts)) : null;
        var ipset = profile.Ipsets.Count > 0 ? WriteIfChanged($"ipset-{profile.Id}.txt", Normalize(profile.Ipsets)) : null;
        return new ProfileFiles(hostlist, ipset);
    }

    internal static string Normalize(IEnumerable<string> entries)
    {
        var lines = entries
            .Select(e => e.Trim().ToLowerInvariant())
            .Where(e => e.Length > 0 && !e.StartsWith('#'))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);
        return string.Join('\n', lines) + "\n";
    }

    private string WriteIfChanged(string fileName, string content)
    {
        if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || fileName.Contains(".."))
        {
            throw new ArgumentException($"Invalid profile id for file name: {fileName}");
        }

        var path = Path.Combine(directory, fileName);
        if (File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == content) return path;
        AtomicFile.WriteAllText(path, content);
        return path;
    }
}

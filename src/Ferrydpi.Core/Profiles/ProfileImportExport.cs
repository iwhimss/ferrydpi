using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Ferrydpi.Core.Common;

namespace Ferrydpi.Core.Profiles;

public enum EntryProblem { Invalid, Duplicate, TooLong }

/// <summary>A rejected line of the editor (1-based line number) and why.</summary>
public sealed record EntryError(int Line, string Text, EntryProblem Problem);

public sealed record EntryCheck(IReadOnlyList<string> Valid, IReadOnlyList<EntryError> Errors);

/// <summary>Checks the domain and CIDR lists users type or import. Only plain data passes; no engine syntax.</summary>
public static partial class EntryValidator
{
    public const int MaxEntries = 2000;

    /// <summary>
    /// One domain per line. "*.example.com" is accepted and stored as "example.com" (subdomains always match).
    /// International names become punycode. Empty lines and "#" comments are skipped.
    /// </summary>
    public static EntryCheck Hosts(string text) => Check(text, NormalizeHost);

    /// <summary>One IPv4/IPv6 address or CIDR range per line.</summary>
    public static EntryCheck Cidrs(string text) => Check(text, NormalizeCidr);

    private static EntryCheck Check(string text, Func<string, string?> normalize)
    {
        var valid = new List<string>();
        var errors = new List<EntryError>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var lines = (text ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var raw = lines[i].Trim();
            if (raw.Length == 0 || raw.StartsWith('#')) continue;
            if (valid.Count >= MaxEntries)
            {
                errors.Add(new EntryError(i + 1, raw, EntryProblem.TooLong));
                break;
            }

            var value = normalize(raw);
            if (value is null) errors.Add(new EntryError(i + 1, raw, EntryProblem.Invalid));
            else if (!seen.Add(value)) errors.Add(new EntryError(i + 1, raw, EntryProblem.Duplicate));
            else valid.Add(value);
        }

        return new EntryCheck(valid, errors);
    }

    internal static string? NormalizeHost(string raw)
    {
        var s = raw.Trim().TrimEnd('.').ToLowerInvariant();
        if (s.StartsWith("*.", StringComparison.Ordinal)) s = s[2..];
        if (s.Length == 0 || s.Length > 253) return null;
        try
        {
            s = new IdnMapping().GetAscii(s);
        }
        catch (ArgumentException)
        {
            return null;
        }

        var labels = s.Split('.');
        if (labels.Length < 2 || !labels.All(l => Label().IsMatch(l)) || labels[^1].All(char.IsAsciiDigit)) return null;
        return s;
    }

    internal static string? NormalizeCidr(string raw)
    {
        var s = raw.Trim();
        if (IPNetwork.TryParse(s, out var net)) return net.ToString();
        return IPAddress.TryParse(s, out var ip) && !s.Contains('/', StringComparison.Ordinal) ? ip.ToString() : null;
    }

    [GeneratedRegex("^(?!-)[a-z0-9-]{1,63}(?<!-)$")]
    private static partial Regex Label();
}

/// <summary>
/// <c>.ferryprofile</c> files: a name, domains and optional CIDR ranges. Nothing else is read, so a shared file
/// cannot carry engine arguments, ports, test URLs or commands; unknown fields reject the file.
/// </summary>
public static class ProfileImportExport
{
    public const string Extension = ".ferryprofile";
    public const string Format = "ferrydpi-profile";
    public const int Version = 1;
    private const int MaxBytes = 512 * 1024;
    private static readonly HashSet<string> Allowed = ["format", "version", "name", "hosts", "ipsets"];

    public static string Export(Profile profile) => JsonSerializer.Serialize(new
    {
        format = Format,
        version = Version,
        name = profile.Name,
        hosts = profile.Hosts,
        ipsets = profile.Ipsets,
    }, AtomicFile.JsonOptions);

    /// <summary>Returns the profile data (id not set) or throws <see cref="InvalidDataException"/> with a short reason.</summary>
    public static (LocalizedText Name, EntryCheck Hosts, EntryCheck Ipsets) Import(string json)
    {
        if (json.Length > MaxBytes) throw new InvalidDataException("too large");
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            throw new InvalidDataException("not json");
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw new InvalidDataException("not an object");
            foreach (var p in root.EnumerateObject())
            {
                if (!Allowed.Contains(p.Name)) throw new InvalidDataException($"unknown field '{p.Name}'");
            }

            if (!root.TryGetProperty("format", out var f) || f.GetString() != Format) throw new InvalidDataException("not a Ferrydpi profile");
            if (!root.TryGetProperty("version", out var v) || !v.TryGetInt32(out var ver) || ver != Version) throw new InvalidDataException("unsupported version");

            var name = new LocalizedText();
            if (root.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.Object)
            {
                foreach (var p in n.EnumerateObject())
                {
                    if (p.Name is not ("tr" or "en") || p.Value.ValueKind != JsonValueKind.String) throw new InvalidDataException("bad name");
                    var text = p.Value.GetString()!.Trim();
                    if (text.Length > 40) text = text[..40];
                    if (p.Name == "tr") name.Tr = text;
                    else name.En = text;
                }
            }

            if (name.Tr.Length == 0 && name.En.Length == 0) throw new InvalidDataException("no name");
            var hosts = EntryValidator.Hosts(string.Join('\n', Strings(root, "hosts")));
            var ipsets = EntryValidator.Cidrs(string.Join('\n', Strings(root, "ipsets")));
            if (hosts.Valid.Count == 0 && ipsets.Valid.Count == 0) throw new InvalidDataException("empty");
            return (name, hosts, ipsets);
        }
    }

    private static IEnumerable<string> Strings(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var a)) yield break;
        if (a.ValueKind != JsonValueKind.Array) throw new InvalidDataException($"bad {name}");
        foreach (var e in a.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.String) throw new InvalidDataException($"bad {name}");
            yield return e.GetString()!.Replace("\n", string.Empty, StringComparison.Ordinal);
        }
    }
}

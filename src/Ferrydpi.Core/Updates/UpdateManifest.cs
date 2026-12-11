using System.Text.Json;
using System.Text.RegularExpressions;
using Ferrydpi.Core.Common;
using Ferrydpi.Core.Security;

namespace Ferrydpi.Core.Updates;

public static class UpdateAssetKind
{
    public const string Installer = "installer";
    public const string Portable = "portable";
}

public sealed class UpdateAsset
{
    public string Kind { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public long Size { get; set; }

    public string Sha256 { get; set; } = string.Empty;
}

/// <summary>
/// <c>update.json</c> attached to every release and signed with the same Ed25519 key as the strategy list
/// (<c>update.json.sig</c>). The client trusts nothing in it before the signature checks out.
/// </summary>
public sealed partial class UpdateManifest
{
    public const int CurrentSchemaVersion = 1;

    /// <summary>Assets may only come from this repository's release downloads.</summary>
    public const string AllowedUrlPrefix = "https://github.com/iwhimss/ferrydpi/releases/download/";

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public string Version { get; set; } = string.Empty;

    /// <summary>"stable" or "beta".</summary>
    public string Channel { get; set; } = "beta";

    public DateTimeOffset PublishedAt { get; set; }

    /// <summary>Oldest version that can update to this one directly (null: any).</summary>
    public string? MinUpgradeFrom { get; set; }

    /// <summary>Release notes by language ("tr", "en").</summary>
    public Dictionary<string, string> Notes { get; set; } = new();

    public List<UpdateAsset> Assets { get; set; } = new();

    public SemVersion ParsedVersion => SemVersion.Parse(Version);

    public UpdateAsset? Asset(string kind) => Assets.FirstOrDefault(a => a.Kind == kind);

    /// <summary>Signature first, then shape. Returns null and a reason when anything is off.</summary>
    public static UpdateManifest? TryLoad(byte[] json, string? signature, SignatureVerifier verifier, out string? reason)
    {
        reason = null;
        if (signature is null || !verifier.Verify(json, signature))
        {
            reason = "signature";
            return null;
        }

        UpdateManifest? m;
        try
        {
            m = JsonSerializer.Deserialize<UpdateManifest>(json, AtomicFile.JsonOptions);
        }
        catch (JsonException)
        {
            reason = "json";
            return null;
        }

        reason = m is null ? "empty" : m.Validate();
        return reason is null ? m : null;
    }

    internal string? Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion) return "schema";
        if (!SemVersion.TryParse(Version, out _)) return "version";
        if (MinUpgradeFrom is not null && !SemVersion.TryParse(MinUpgradeFrom, out _)) return "minUpgradeFrom";
        if (Channel is not ("stable" or "beta")) return "channel";
        if (Assets.Count == 0) return "assets";
        foreach (var a in Assets)
        {
            if (a.Kind is not (UpdateAssetKind.Installer or UpdateAssetKind.Portable)) return "asset kind";
            if (!a.Url.StartsWith(AllowedUrlPrefix, StringComparison.Ordinal) || a.Url.Contains("..", StringComparison.Ordinal)) return "asset url";
            if (a.Size <= 0 || a.Size > 512L * 1024 * 1024) return "asset size";
            if (!Sha256Pattern().IsMatch(a.Sha256)) return "asset sha256";
        }

        return null;
    }

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex Sha256Pattern();
}

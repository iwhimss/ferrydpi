using System.Text;
using Ferrydpi.Core.Security;
using Ferrydpi.Core.Updates;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;

namespace Ferrydpi.Core.Tests.Updates;

public class SemVersionTests
{
    [Theory]
    [InlineData("0.4.0", "0.3.9")]
    [InlineData("1.0.0", "1.0.0-rc.1")]
    [InlineData("1.0.0-rc.2", "1.0.0-rc.1")]
    [InlineData("1.0.0-rc.10", "1.0.0-rc.2")]
    [InlineData("1.0.0-beta", "1.0.0-alpha.9")]
    [InlineData("1.0.0-alpha.1", "1.0.0-alpha")]
    [InlineData("v0.4.1-test", "0.4.0")]
    public void Orders_by_semver_rules(string newer, string older) =>
        Assert.True(SemVersion.Parse(newer) > SemVersion.Parse(older));

    [Theory]
    [InlineData("1.2")]
    [InlineData("1.2.x")]
    [InlineData("1.2.3-")]
    [InlineData("1.2.3-a..b")]
    [InlineData("")]
    public void Rejects_bad_versions(string text) => Assert.False(SemVersion.TryParse(text, out _));

    [Fact]
    public void Build_metadata_is_ignored() => Assert.Equal(0, SemVersion.Parse("1.0.0+abc").CompareTo(SemVersion.Parse("1.0.0")));
}

public class UpdateManifestTests
{
    private readonly Ed25519PrivateKeyParameters _key = new(new SecureRandom());

    private SignatureVerifier Verifier => new([Convert.ToBase64String(_key.GeneratePublicKey().GetEncoded())]);

    internal static string Json(string url = "https://github.com/iwhimss/ferrydpi/releases/download/v0.4.1/Ferrydpi-0.4.1-win-x64-setup.exe",
        string version = "0.4.1", string channel = "beta") => $$"""
        {"schemaVersion":1,"version":"{{version}}","channel":"{{channel}}","publishedAt":"2026-12-11T00:00:00Z","minUpgradeFrom":null,
         "notes":{"tr":"Notlar","en":"Notes"},
         "assets":[{"kind":"installer","url":"{{url}}","size":1234,"sha256":"{{new string('a', 64)}}"}]}
        """;

    private string Sign(byte[] data)
    {
        var signer = new Ed25519Signer();
        signer.Init(true, _key);
        signer.BlockUpdate(data, 0, data.Length);
        return SignatureVerifier.Format(SignatureVerifier.KeyId(_key.GeneratePublicKey().GetEncoded()), signer.GenerateSignature());
    }

    [Fact]
    public void Valid_signed_manifest_loads()
    {
        var bytes = Encoding.UTF8.GetBytes(Json());
        var m = UpdateManifest.TryLoad(bytes, Sign(bytes), Verifier, out var reason);

        Assert.Null(reason);
        Assert.Equal(SemVersion.Parse("0.4.1"), m!.ParsedVersion);
        Assert.Equal(1234, m.Asset(UpdateAssetKind.Installer)!.Size);
        Assert.Null(m.Asset(UpdateAssetKind.Portable));
    }

    [Fact]
    public void Changed_byte_is_rejected()
    {
        var bytes = Encoding.UTF8.GetBytes(Json());
        var sig = Sign(bytes);
        bytes[^5] ^= 1;

        Assert.Null(UpdateManifest.TryLoad(bytes, sig, Verifier, out var reason));
        Assert.Equal("signature", reason);
    }

    [Fact]
    public void Missing_or_foreign_signature_is_rejected()
    {
        var bytes = Encoding.UTF8.GetBytes(Json());
        Assert.Null(UpdateManifest.TryLoad(bytes, null, Verifier, out _));
        Assert.Null(UpdateManifest.TryLoad(bytes, Sign(bytes), new SignatureVerifier(), out var reason)); // built-in key, not ours
        Assert.Equal("signature", reason);
    }

    [Theory]
    [InlineData("https://evil.example/Ferrydpi-setup.exe", "0.4.1", "beta", "asset url")]
    [InlineData("http://github.com/iwhimss/ferrydpi/releases/download/v0.4.1/x.exe", "0.4.1", "beta", "asset url")]
    [InlineData("https://github.com/iwhimss/ferrydpi/releases/download/../../other/x.exe", "0.4.1", "beta", "asset url")]
    [InlineData("https://github.com/iwhimss/ferrydpi/releases/download/v1/x.exe", "one", "beta", "version")]
    [InlineData("https://github.com/iwhimss/ferrydpi/releases/download/v1/x.exe", "0.4.1", "nightly", "channel")]
    public void Signed_but_invalid_content_is_rejected(string url, string version, string channel, string expected)
    {
        var bytes = Encoding.UTF8.GetBytes(Json(url, version, channel));
        Assert.Null(UpdateManifest.TryLoad(bytes, Sign(bytes), Verifier, out var reason));
        Assert.Equal(expected, reason);
    }

    /// <summary>Checks a manifest written by build/make-update-manifest.ps1 (set FERRYDPI_MANIFEST to its path).</summary>
    [Fact]
    public void Manifest_from_the_release_script_is_valid()
    {
        var path = Environment.GetEnvironmentVariable("FERRYDPI_MANIFEST");
        if (path is null) return;
        var bytes = File.ReadAllBytes(path);
        var m = UpdateManifest.TryLoad(bytes, Sign(bytes), Verifier, out var reason);
        Assert.True(m is not null, reason);
        Assert.NotNull(m!.Asset(UpdateAssetKind.Installer));
        Assert.NotNull(m.Asset(UpdateAssetKind.Portable));
    }
}

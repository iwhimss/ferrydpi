using System.Security.Cryptography;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace Ferrydpi.Core.Security;

/// <summary>
/// Ed25519 detached signatures. A signature file is one line: <c>ed25519 &lt;keyId&gt; &lt;base64 signature&gt;</c>,
/// where keyId is the first 16 hex characters of SHA-256(public key). Several trusted keys can be
/// listed so a key can be rotated without breaking older lists.
/// </summary>
public sealed class SignatureVerifier
{
    /// <summary>Public keys trusted for strategy lists and (from v0.4) releases. Private keys never enter the repository.</summary>
    public static readonly IReadOnlyList<string> TrustedPublicKeys =
    [
        "6eo2SnzwkzZP1jlrTl4NkxAe6/joCdUkXuTy/+bP+Js=",
    ];

    private readonly Dictionary<string, Ed25519PublicKeyParameters> _keys;

    public SignatureVerifier(IEnumerable<string>? publicKeysBase64 = null)
    {
        _keys = (publicKeysBase64 ?? TrustedPublicKeys)
            .Select(Convert.FromBase64String)
            .ToDictionary(KeyId, k => new Ed25519PublicKeyParameters(k, 0));
    }

    public static string KeyId(byte[] publicKey) => Convert.ToHexString(SHA256.HashData(publicKey))[..16].ToLowerInvariant();

    public static string Format(string keyId, byte[] signature) => $"ed25519 {keyId} {Convert.ToBase64String(signature)}";

    /// <summary>True only when the signature file names a trusted key and the signature matches every byte of data.</summary>
    public bool Verify(ReadOnlySpan<byte> data, string signatureFile)
    {
        var parts = signatureFile.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3 || parts[0] != "ed25519") return false;
        if (!_keys.TryGetValue(parts[1], out var key)) return false;

        byte[] signature;
        try
        {
            signature = Convert.FromBase64String(parts[2]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (signature.Length != Ed25519PrivateKeyParameters.SignatureSize) return false;
        var verifier = new Ed25519Signer();
        verifier.Init(false, key);
        verifier.BlockUpdate(data);
        return verifier.VerifySignature(signature);
    }
}

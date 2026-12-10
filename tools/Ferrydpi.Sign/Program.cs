using System.Security.Cryptography;
using Ferrydpi.Core.Security;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;

// Ferrydpi signing tool. Usage:
//   ferrydpi-sign keygen [--key <file>]          new key pair; private key is DPAPI-protected for this Windows user
//   ferrydpi-sign pubkey [--key <file>]          print the public key and key id
//   ferrydpi-sign sign <file> [--key <file>]     write <file>.sig
//   ferrydpi-sign verify <file>                  check <file>.sig against the keys built into Ferrydpi
// The private key never goes into the repository. Back it up (see docs/strategies.md).

var defaultKey = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Ferrydpi-signing", "ed25519.key");
var keyPath = Option("--key") ?? defaultKey;
var command = args.FirstOrDefault();

try
{
    switch (command)
    {
        case "keygen":
            if (File.Exists(keyPath)) return Fail($"A key already exists at {keyPath}. Refusing to overwrite it.");
            var priv = new Ed25519PrivateKeyParameters(new SecureRandom());
            Directory.CreateDirectory(Path.GetDirectoryName(keyPath)!);
            File.WriteAllBytes(keyPath, ProtectedData.Protect(priv.GetEncoded(), null, DataProtectionScope.CurrentUser));
            Console.WriteLine($"Private key (DPAPI, this Windows user only): {keyPath}");
            PrintPublic(priv);
            return 0;

        case "pubkey":
            PrintPublic(LoadKey());
            return 0;

        case "sign":
        {
            var file = args.ElementAtOrDefault(1) ?? throw new ArgumentException("File missing");
            var key = LoadKey();
            var signer = new Ed25519Signer();
            signer.Init(true, key);
            var data = File.ReadAllBytes(file);
            signer.BlockUpdate(data, 0, data.Length);
            var keyId = SignatureVerifier.KeyId(key.GeneratePublicKey().GetEncoded());
            File.WriteAllText(file + ".sig", SignatureVerifier.Format(keyId, signer.GenerateSignature()) + "\n");
            Console.WriteLine($"Signed {file} with key {keyId}");
            return new SignatureVerifier([Convert.ToBase64String(key.GeneratePublicKey().GetEncoded())]).Verify(data, File.ReadAllText(file + ".sig")) ? 0 : Fail("Self-check failed");
        }

        case "verify":
        {
            var file = args.ElementAtOrDefault(1) ?? throw new ArgumentException("File missing");
            var ok = new SignatureVerifier().Verify(File.ReadAllBytes(file), File.ReadAllText(file + ".sig"));
            Console.WriteLine(ok ? "OK: signed by a key built into Ferrydpi" : "INVALID signature");
            return ok ? 0 : 1;
        }

        default:
            Console.WriteLine("ferrydpi-sign keygen | pubkey | sign <file> | verify <file>  [--key <file>]");
            return 2;
    }
}
catch (Exception ex) when (ex is IOException or CryptographicException or ArgumentException or UnauthorizedAccessException)
{
    return Fail(ex.Message);
}

Ed25519PrivateKeyParameters LoadKey() =>
    new(ProtectedData.Unprotect(File.ReadAllBytes(keyPath), null, DataProtectionScope.CurrentUser), 0);

void PrintPublic(Ed25519PrivateKeyParameters key)
{
    var pub = key.GeneratePublicKey().GetEncoded();
    Console.WriteLine($"Public key: {Convert.ToBase64String(pub)}");
    Console.WriteLine($"Key id:     {SignatureVerifier.KeyId(pub)}");
}

string? Option(string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}

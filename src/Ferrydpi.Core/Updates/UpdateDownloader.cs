using System.Net;
using System.Net.Http.Headers;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Updates;

public sealed class UpdateVerificationException(string message) : Exception(message);

/// <summary>
/// A downloaded file whose size and SHA256 matched the signed manifest. It stays open without write or delete
/// sharing until disposed, so nothing can swap it between the check and its use.
/// </summary>
public sealed class VerifiedFile : IDisposable
{
    private readonly FileStream _lock;

    internal VerifiedFile(string path, FileStream locked)
    {
        Path = path;
        _lock = locked;
    }

    public string Path { get; }

    public Stream OpenRead()
    {
        _lock.Position = 0;
        return new NonClosingStream(_lock);
    }

    public void Dispose() => _lock.Dispose();

    private sealed class NonClosingStream(Stream inner) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

/// <summary>Downloads update assets into cache/updates, resuming a partial file, and verifies them.</summary>
public sealed partial class UpdateDownloader
{
    private readonly HttpClient _http;
    private readonly string _directory;
    private readonly bool _restrictAccess;
    private readonly ILogger _logger;

    /// <param name="restrictAccess">Installed mode: only SYSTEM and Administrators may write the folder (ProgramData lets users create files).</param>
    public UpdateDownloader(HttpClient http, string directory, bool restrictAccess, ILogger<UpdateDownloader>? logger = null)
    {
        _http = http;
        _directory = directory;
        _restrictAccess = restrictAccess;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    public string Directory => _directory;

    public async Task<VerifiedFile> DownloadAsync(UpdateAsset asset, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        PrepareDirectory();
        var name = Uri.UnescapeDataString(new Uri(asset.Url).Segments[^1]);
        if (!SafeName().IsMatch(name)) throw new UpdateVerificationException("file name");
        var final = Path.Combine(_directory, name);
        var part = final + ".part";

        if (File.Exists(final))
        {
            var existing = TryVerify(final, asset);
            if (existing is not null) return existing;
            File.Delete(final);
        }

        long have = File.Exists(part) ? new FileInfo(part).Length : 0;
        if (have > asset.Size)
        {
            File.Delete(part);
            have = 0;
        }

        if (have < asset.Size)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, asset.Url);
            if (have > 0) request.Headers.Range = new RangeHeaderValue(have, null);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var append = have > 0 && response.StatusCode == HttpStatusCode.PartialContent;
            if (!append) have = 0;
            _logger.LogInformation("Downloading {Name} from byte {From}", name, have);

            await using (var input = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            await using (var output = new FileStream(part, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await input.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    have += read;
                    if (have > asset.Size) break;
                    await output.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    progress?.Report((double)have / asset.Size);
                }
            }
        }

        File.Move(part, final, overwrite: true);
        var verified = TryVerify(final, asset);
        if (verified is not null) return verified;
        TryDelete(final);
        _logger.LogWarning("Downloaded {Name} does not match the signed manifest; deleted", name);
        throw new UpdateVerificationException("sha256");
    }

    /// <summary>Removes everything but the files of <paramref name="keepVersion"/> (old downloads, staging folders).</summary>
    public void Clean(string? keepVersion = null)
    {
        if (!System.IO.Directory.Exists(_directory)) return;
        foreach (var entry in new DirectoryInfo(_directory).EnumerateFileSystemInfos())
        {
            if (keepVersion is not null && entry.Name.Contains(keepVersion, StringComparison.Ordinal)) continue;
            try
            {
                if (entry is DirectoryInfo d) d.Delete(recursive: true);
                else entry.Delete();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogInformation("Cannot remove old update file {Name}: {Reason}", entry.Name, ex.Message);
            }
        }
    }

    public static string Sha256(Stream stream) => Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();

    private static VerifiedFile? TryVerify(string path, UpdateAsset asset)
    {
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            if (stream.Length == asset.Size && Sha256(stream) == asset.Sha256)
            {
                stream.Position = 0;
                return new VerifiedFile(path, stream);
            }
        }
        catch (IOException)
        {
        }

        stream.Dispose();
        return null;
    }

    private void PrepareDirectory()
    {
        var dir = System.IO.Directory.CreateDirectory(_directory);
        if (!_restrictAccess || !OperatingSystem.IsWindows()) return;
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        foreach (var sid in new[] { WellKnownSidType.LocalSystemSid, WellKnownSidType.BuiltinAdministratorsSid })
        {
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid, null), FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
        }

        security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null),
            FileSystemRights.ReadAndExecute, inherit, PropagationFlags.None, AccessControlType.Allow));
        dir.SetAccessControl(security);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]{0,127}$")]
    private static partial Regex SafeName();
}

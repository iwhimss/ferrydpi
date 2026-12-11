using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Ferrydpi.Core.Security;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Tests.Infrastructure;
using Ferrydpi.Core.Updates;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;

namespace Ferrydpi.Core.Tests.Updates;

public sealed class UpdateCheckerTests : IDisposable
{
    private const string Base = "https://github.com/iwhimss/ferrydpi/releases/download/";
    private readonly TempDir _dir = new();
    private readonly Ed25519PrivateKeyParameters _key = new(new SecureRandom());
    private int _requests;

    public void Dispose() => _dir.Dispose();

    private static ReleaseInfo Release(string tag, bool pre = true, bool draft = false, bool assets = true) =>
        new(tag, draft, pre, assets
            ? new Dictionary<string, string> { ["update.json"] = $"{Base}{tag}/update.json", ["update.json.sig"] = $"{Base}{tag}/update.json.sig" }
            : new Dictionary<string, string>());

    [Fact]
    public void Picks_the_newest_eligible_release()
    {
        var current = SemVersion.Parse("1.2.0");
        var releases = new[] { Release("v1.3.0", pre: false), Release("v1.4.0-rc.1"), Release("v1.5.0", pre: false, draft: true), Release("v1.6.0", pre: false, assets: false), Release("v1.1.0", pre: false) };

        Assert.Equal("v1.3.0", UpdateChecker.PickRelease(releases, current, includeBeta: false)!.Tag);
        Assert.Equal("v1.4.0-rc.1", UpdateChecker.PickRelease(releases, current, includeBeta: true)!.Tag);
        Assert.Null(UpdateChecker.PickRelease([Release("v1.2.0", pre: false)], current, includeBeta: true));
    }

    [Fact]
    public void Before_1_0_betas_are_always_offered() =>
        Assert.Equal("v0.4.1", UpdateChecker.PickRelease([Release("v0.4.1")], SemVersion.Parse("0.4.0"), includeBeta: false)!.Tag);

    [Fact]
    public void Parses_the_github_release_list()
    {
        const string json = """
            [{"tag_name":"v0.4.1","draft":false,"prerelease":true,"assets":[{"name":"update.json","browser_download_url":"https://x/update.json"}]},
             {"tag_name":"v0.4.0","draft":true,"prerelease":false,"assets":[]}]
            """;
        var list = UpdateChecker.ParseReleases(json);
        Assert.Equal(2, list.Count);
        Assert.True(list[0].Prerelease);
        Assert.Equal("https://x/update.json", list[0].Assets["update.json"]);
        Assert.True(list[1].Draft);
    }

    private string Manifest(string version, string? assetTag = null, string? minFrom = null, string channel = "beta") => $$"""
        {"schemaVersion":1,"version":"{{version}}","channel":"{{channel}}","publishedAt":"2026-12-11T00:00:00Z","minUpgradeFrom":{{(minFrom is null ? "null" : $"\"{minFrom}\"")}},
         "notes":{"tr":"Yeni","en":"New"},
         "assets":[{"kind":"installer","url":"{{Base}}v{{assetTag ?? version}}/Ferrydpi-{{version}}-win-x64-setup.exe","size":10,"sha256":"{{new string('b', 64)}}"}]}
        """;

    private string Sign(string text)
    {
        var data = Encoding.UTF8.GetBytes(text);
        var signer = new Ed25519Signer();
        signer.Init(true, _key);
        signer.BlockUpdate(data, 0, data.Length);
        return SignatureVerifier.Format(SignatureVerifier.KeyId(_key.GeneratePublicKey().GetEncoded()), signer.GenerateSignature());
    }

    private (UpdateChecker Checker, SettingsStore Settings) Create(string tag, string manifest, string? signature = null, Action<AppSettings>? configure = null, string current = "0.4.0", bool prerelease = true)
    {
        var settings = new SettingsStore(_dir.File("settings.json"));
        settings.Update(s =>
        {
            s.FirstRunCompleted = true;
            configure?.Invoke(s);
        });
        var releases = $$"""
            [{"tag_name":"{{tag}}","draft":false,"prerelease":{{(prerelease ? "true" : "false")}},"assets":[
            {"name":"update.json","browser_download_url":"{{Base}}{{tag}}/update.json"},
            {"name":"update.json.sig","browser_download_url":"{{Base}}{{tag}}/update.json.sig"}]}]
            """;
        var sig = signature ?? Sign(manifest);
        var http = new HttpClient(new StubHandler(r =>
        {
            Interlocked.Increment(ref _requests);
            var path = r.RequestUri!.AbsolutePath;
            return path.EndsWith(".sig", StringComparison.Ordinal) ? sig : path.EndsWith("update.json", StringComparison.Ordinal) ? manifest : releases;
        }));
        var verifier = new SignatureVerifier([Convert.ToBase64String(_key.GeneratePublicKey().GetEncoded())]);
        return (new UpdateChecker(http, verifier, settings, _dir.File("update-check.json"), SemVersion.Parse(current)), settings);
    }

    [Fact]
    public async Task Signed_newer_release_is_offered()
    {
        var (checker, _) = Create("v0.4.1", Manifest("0.4.1"));
        var result = await checker.CheckAsync(manual: false);

        Assert.Equal(UpdateCheckOutcome.Available, result.Outcome);
        Assert.Equal("0.4.1", result.Manifest!.Version);
        Assert.False(result.ManualOnly);
        Assert.NotNull(checker.LastChecked);
    }

    [Fact]
    public async Task Stable_channel_needs_a_signed_stable_manifest_not_just_the_github_flag()
    {
        // Release marked non-prerelease on GitHub, but the signed manifest says beta: a stable user is not offered it.
        var (beta, _) = Create("v1.0.1", Manifest("1.0.1"), current: "1.0.0", prerelease: false);
        Assert.Equal(UpdateCheckOutcome.UpToDate, (await beta.CheckAsync(manual: true)).Outcome);

        var (stable, _) = Create("v1.0.1", Manifest("1.0.1", channel: "stable"), current: "1.0.0", prerelease: false);
        Assert.Equal(UpdateCheckOutcome.Available, (await stable.CheckAsync(manual: true)).Outcome);

        var (optedIn, _) = Create("v1.0.1", Manifest("1.0.1"), current: "1.0.0", prerelease: true, configure: s => s.IncludeBetaUpdates = true);
        Assert.Equal(UpdateCheckOutcome.Available, (await optedIn.CheckAsync(manual: true)).Outcome);
    }

    [Fact]
    public async Task Tampered_manifest_is_rejected()
    {
        var good = Manifest("0.4.1");
        var (checker, _) = Create("v0.4.1", good.Replace("Yeni", "Yen!"), signature: Sign(good));
        var result = await checker.CheckAsync(manual: true);

        Assert.Equal(UpdateCheckOutcome.Rejected, result.Outcome);
        Assert.Equal("signature", result.Reason);
    }

    [Fact]
    public async Task Manifest_must_match_its_release()
    {
        Assert.Equal("tag mismatch", (await Create("v0.4.2", Manifest("0.4.1")).Checker.CheckAsync(true)).Reason);
        Assert.Equal("asset from another release", (await Create("v0.4.1", Manifest("0.4.1", assetTag: "0.3.0")).Checker.CheckAsync(true)).Reason);
    }

    [Fact]
    public async Task Skipped_version_is_only_shown_on_a_manual_check()
    {
        var (checker, _) = Create("v0.4.1", Manifest("0.4.1"), configure: s => s.SkippedUpdateVersion = "0.4.1");

        Assert.Equal(UpdateCheckOutcome.UpToDate, (await checker.CheckAsync(manual: false)).Outcome);
        Assert.Equal(UpdateCheckOutcome.Available, (await checker.CheckAsync(manual: true)).Outcome);
    }

    [Fact]
    public async Task Min_upgrade_from_asks_for_a_manual_download()
    {
        var result = await Create("v0.4.1", Manifest("0.4.1", minFrom: "0.3.0")).Checker.CheckAsync(true);
        Assert.Equal(UpdateCheckOutcome.Available, result.Outcome);
        Assert.False(result.ManualOnly);

        result = await Create("v0.5.0", Manifest("0.5.0", minFrom: "0.4.5")).Checker.CheckAsync(true);
        Assert.True(result.ManualOnly);
    }

    [Fact]
    public async Task Nothing_is_sent_when_the_setting_is_off_or_before_first_run()
    {
        var (checker, settings) = Create("v0.4.1", Manifest("0.4.1"), configure: s => s.AllowUpdateCheck = false);
        Assert.Equal(UpdateCheckOutcome.Disabled, (await checker.CheckAsync(manual: true)).Outcome);

        settings.Update(s =>
        {
            s.AllowUpdateCheck = true;
            s.FirstRunCompleted = false;
        });
        Assert.Equal(UpdateCheckOutcome.Disabled, (await checker.CheckAsync(manual: true)).Outcome);
        Assert.Equal(0, _requests);
    }
}

public sealed class UpdateDownloaderTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly byte[] _payload = RandomNumberGenerator.GetBytes(200_000);

    public void Dispose() => _dir.Dispose();

    private UpdateAsset Asset(byte[]? hashOf = null) => new()
    {
        Kind = UpdateAssetKind.Installer,
        Url = "https://github.com/iwhimss/ferrydpi/releases/download/v0.4.1/Ferrydpi-0.4.1-win-x64-setup.exe",
        Size = _payload.Length,
        Sha256 = Convert.ToHexString(SHA256.HashData(hashOf ?? _payload)).ToLowerInvariant(),
    };

    private sealed class RangeHandler(byte[] payload) : HttpMessageHandler
    {
        public long? LastRangeFrom { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var from = request.Headers.Range?.Ranges.First().From;
            LastRangeFrom = from;
            var body = from is { } f ? payload[(int)f..] : payload;
            var response = new HttpResponseMessage(from is null ? HttpStatusCode.OK : HttpStatusCode.PartialContent) { Content = new ByteArrayContent(body) };
            if (from is not null) response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from.Value, payload.Length - 1, payload.Length);
            return Task.FromResult(response);
        }
    }

    [Fact]
    public async Task Resumes_a_partial_download_and_verifies_it()
    {
        var handler = new RangeHandler(_payload);
        var downloader = new UpdateDownloader(new HttpClient(handler), _dir.Path, restrictAccess: false);
        await File.WriteAllBytesAsync(_dir.File("Ferrydpi-0.4.1-win-x64-setup.exe.part"), _payload[..50_000]);

        using var file = await downloader.DownloadAsync(Asset());

        Assert.Equal(50_000, handler.LastRangeFrom);
        Assert.Equal(_payload, await File.ReadAllBytesAsync(file.Path));
        Assert.Throws<IOException>(() => File.WriteAllText(file.Path, "swap")); // locked while in use
    }

    [Fact]
    public async Task Wrong_hash_is_deleted_and_reported()
    {
        var downloader = new UpdateDownloader(new HttpClient(new RangeHandler(_payload)), _dir.Path, restrictAccess: false);

        await Assert.ThrowsAsync<UpdateVerificationException>(() => downloader.DownloadAsync(Asset(hashOf: [1, 2, 3])));
        Assert.Empty(Directory.GetFiles(_dir.Path));
    }
}

public sealed class PortableUpdaterTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose()
    {
        // System32 copies keep their read-only attribute.
        // The stand-in exe the updater started last may still be closing.
        for (var i = 0; i < 20; i++)
        {
            try
            {
                foreach (var f in Directory.EnumerateFiles(_dir.Path, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
                Directory.Delete(_dir.Path, recursive: true);
                return;
            }
            catch (UnauthorizedAccessException)
            {
                Thread.Sleep(250);
            }
            catch (IOException)
            {
                Thread.Sleep(250);
            }
        }
    }

    private static string UpdaterDll()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Ferrydpi.sln"))) dir = dir.Parent;
        var config = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ? "Release" : "Debug";
        return Path.Combine(dir!.FullName, "src", "Ferrydpi.Updater", "bin", config, "net8.0-windows", "win-x64", "Ferrydpi.Updater.dll");
    }

    [Fact]
    public void New_version_that_does_not_start_is_rolled_back()
    {
        // "Ferrydpi.exe" in both versions is a tool that exits at once, so the new one never reports a good start.
        var where = Path.Combine(Environment.SystemDirectory, "where.exe");
        var target = Directory.CreateDirectory(_dir.File("app")).FullName;
        var source = Directory.CreateDirectory(_dir.File("staged")).FullName;
        File.Copy(where, Path.Combine(target, "Ferrydpi.exe"));
        File.WriteAllText(Path.Combine(target, "old.txt"), "old");
        Directory.CreateDirectory(Path.Combine(target, "data"));
        File.WriteAllText(Path.Combine(target, "data", "settings.json"), "{}");
        File.Copy(where, Path.Combine(source, "Ferrydpi.exe"));
        File.WriteAllText(Path.Combine(source, "new.txt"), "new");

        var psi = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in new[] { UpdaterDll(), "--source", source, "--target", target, "--ok-file", Path.Combine(target, "data", "ok"), "--start-wait", "15", "--log", _dir.File("updater.log") })
        {
            psi.ArgumentList.Add(a);
        }

        using var p = Process.Start(psi)!;
        Assert.True(p.WaitForExit(60_000));

        Assert.Equal(4, p.ExitCode);
        Assert.True(File.Exists(Path.Combine(target, "old.txt")));
        Assert.False(File.Exists(Path.Combine(target, "new.txt")));
        Assert.Equal("{}", File.ReadAllText(Path.Combine(target, "data", "settings.json")));
    }
}

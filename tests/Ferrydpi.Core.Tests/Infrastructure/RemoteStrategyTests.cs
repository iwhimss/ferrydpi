using System.Net;
using System.Text;
using Ferrydpi.Core.Security;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Strategies;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;

namespace Ferrydpi.Core.Tests.Infrastructure;

public sealed class RemoteStrategyTests : IDisposable
{
    private static readonly Uri Primary = new("https://primary.test/strategies.json");
    private static readonly Uri Mirror = new("https://mirror.test/strategies.json");

    private readonly TempDir _dir = new();
    private readonly Ed25519PrivateKeyParameters _key = new(new SecureRandom());
    private readonly Ed25519PrivateKeyParameters _otherKey = new(new SecureRandom());

    public void Dispose() => _dir.Dispose();

    private SignatureVerifier Verifier => new([Convert.ToBase64String(_key.GeneratePublicKey().GetEncoded())]);

    private static string List(int version, string? minApp = null) => $$"""
        {"schemaVersion":1,"listVersion":{{version}},"publishedAt":"2026-12-11T00:00:00Z"{{(minApp is null ? "" : $",\"minAppVersion\":\"{minApp}\"")}},
         "strategies":[{"id":"remote-{{version}}","engine":"zapret","protocol":"tcpTls","args":["--dpi-desync=multisplit"],"cost":5}]}
        """;

    private static string Sign(Ed25519PrivateKeyParameters key, byte[] data)
    {
        var signer = new Ed25519Signer();
        signer.Init(true, key);
        signer.BlockUpdate(data, 0, data.Length);
        return SignatureVerifier.Format(SignatureVerifier.KeyId(key.GeneratePublicKey().GetEncoded()), signer.GenerateSignature());
    }

    private (RemoteStrategySource Source, StrategyCatalog Catalog, SettingsStore Settings) Create(Func<Uri, (HttpStatusCode, string)> respond)
    {
        var settings = new SettingsStore(_dir.File("settings.json"));
        settings.Update(s => s.FirstRunCompleted = true);
        var catalog = new StrategyCatalog(appVersion: new Version(0, 2, 0));
        var http = new HttpClient(new Handler(respond));
        return (new RemoteStrategySource(http, catalog, Verifier, settings, _dir.File("cache/strategies.json"), sources: [Primary, Mirror]), catalog, settings);
    }

    private Func<Uri, (HttpStatusCode, string)> Serve(string json, Ed25519PrivateKeyParameters? key = null, Func<string, string>? tamper = null)
    {
        var sig = Sign(key ?? _key, Encoding.UTF8.GetBytes(json));
        return uri => (HttpStatusCode.OK, uri.AbsolutePath.EndsWith(".sig") ? sig : (tamper?.Invoke(json) ?? json));
    }

    [Fact]
    public async Task Signed_newer_list_is_loaded_and_cached()
    {
        var (source, catalog, _) = Create(Serve(List(100)));

        Assert.Equal(RefreshOutcome.Updated, await source.RefreshAsync());
        Assert.Equal(100, catalog.ListVersion);
        Assert.NotNull(catalog.Find("remote-100"));
        Assert.True(File.Exists(_dir.File("cache/strategies.json.sig")));

        // A fresh start picks the list up from the cache without the network.
        var (offline, offlineCatalog, _) = Create(_ => throw new HttpRequestException("offline"));
        offline.LoadCache();
        Assert.Equal(100, offlineCatalog.ListVersion);
    }

    [Fact]
    public async Task Tampered_list_is_rejected_and_built_in_list_stays()
    {
        var (source, catalog, _) = Create(Serve(List(100), tamper: j => j.Replace("multisplit", "fake")));

        Assert.Equal(RefreshOutcome.Rejected, await source.RefreshAsync());
        Assert.Equal("built-in", catalog.Source);
        Assert.False(File.Exists(_dir.File("cache/strategies.json")));
    }

    [Fact]
    public async Task Unknown_key_is_rejected()
    {
        var (source, catalog, _) = Create(Serve(List(100), key: _otherKey));

        Assert.Equal(RefreshOutcome.Rejected, await source.RefreshAsync());
        Assert.Equal("built-in", catalog.Source);
    }

    [Fact]
    public async Task Older_signed_list_cannot_roll_back()
    {
        var (source, catalog, _) = Create(Serve(List(1)));

        Assert.Equal(RefreshOutcome.UpToDate, await source.RefreshAsync());
        Assert.Equal("built-in", catalog.Source);
    }

    [Fact]
    public async Task List_for_newer_app_is_rejected()
    {
        var (source, catalog, _) = Create(Serve(List(100, minApp: "9.0.0")));

        Assert.Equal(RefreshOutcome.Rejected, await source.RefreshAsync());
        Assert.Equal("built-in", catalog.Source);
    }

    [Fact]
    public async Task Broken_json_with_valid_signature_is_rejected()
    {
        var (source, catalog, _) = Create(Serve("{ not json"));

        Assert.Equal(RefreshOutcome.Rejected, await source.RefreshAsync());
        Assert.Equal("built-in", catalog.Source);
    }

    [Fact]
    public async Task Mirror_is_used_when_primary_fails_and_both_down_keeps_current()
    {
        var good = Serve(List(100));
        var (source, catalog, _) = Create(uri => uri.Host == Primary.Host ? throw new HttpRequestException("blocked") : good(uri));
        Assert.Equal(RefreshOutcome.Updated, await source.RefreshAsync());
        Assert.Equal(Mirror.Host, catalog.Source);

        var (down, downCatalog, _) = Create(_ => throw new HttpRequestException("blocked"));
        Assert.Equal(RefreshOutcome.Unreachable, await down.RefreshAsync());
        Assert.Equal("built-in", downCatalog.Source);
    }

    [Fact]
    public async Task Setting_off_means_no_request()
    {
        var requests = 0;
        var (source, _, settings) = Create(uri => { requests++; return (HttpStatusCode.OK, ""); });
        settings.Update(s => s.AllowStrategyUpdates = false);

        Assert.Equal(RefreshOutcome.Disabled, await source.RefreshAsync());
        Assert.Equal(0, requests);
    }

    [Fact]
    public void Repository_list_is_signed_by_the_built_in_key()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var json = File.ReadAllBytes(Path.Combine(root, "strategies", "strategies.json"));
        var sig = File.ReadAllText(Path.Combine(root, "strategies", "strategies.json.sig"));

        Assert.True(new SignatureVerifier().Verify(json, sig), "Run: ferrydpi-sign sign strategies/strategies.json");
    }

    private sealed class Handler(Func<Uri, (HttpStatusCode Status, string Body)> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var (status, body) = respond(request.RequestUri!);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, new UTF8Encoding(false)) });
        }
    }
}

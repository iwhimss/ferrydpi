using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Ferrydpi.Core.Common;
using Ferrydpi.Core.Security;
using Ferrydpi.Core.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Updates;

public enum UpdateCheckOutcome { Disabled, UpToDate, Available, Unreachable, Rejected }

/// <param name="ManualOnly">The new version cannot update this one directly (minUpgradeFrom): download it by hand.</param>
public sealed record UpdateCheckResult(UpdateCheckOutcome Outcome, UpdateManifest? Manifest = null, bool ManualOnly = false, string? Reason = null);

/// <summary>A GitHub release as far as the update check cares.</summary>
public sealed record ReleaseInfo(string Tag, bool Draft, bool Prerelease, IReadOnlyDictionary<string, string> Assets)
{
    public const string ManifestAsset = "update.json";
    public const string SignatureAsset = "update.json.sig";
}

/// <summary>
/// Looks for a newer release on GitHub at start and every 24 hours (unauthenticated API, ETag so an unchanged
/// list costs nothing), then trusts only the release's signed update.json. Nothing is sent when the setting is off
/// or before the first-run privacy step.
/// </summary>
public sealed class UpdateChecker : IDisposable
{
    public static readonly Uri DefaultReleasesApi = new("https://api.github.com/repos/iwhimss/ferrydpi/releases?per_page=20");

    public static readonly TimeSpan DefaultInterval = TimeSpan.FromHours(24);

    private readonly HttpClient _http;
    private readonly SignatureVerifier _verifier;
    private readonly SettingsStore _settings;
    private readonly string _statePath;
    private readonly ILogger _logger;
    private readonly Uri _api;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Timer? _timer;

    public UpdateChecker(HttpClient http, SignatureVerifier verifier, SettingsStore settings, string statePath, SemVersion current,
        ILogger<UpdateChecker>? logger = null, Uri? api = null)
    {
        _http = http;
        _verifier = verifier;
        _settings = settings;
        _statePath = statePath;
        Current = current;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        _api = api ?? DefaultReleasesApi;
    }

    public SemVersion Current { get; }

    public UpdateCheckResult? LastResult { get; private set; }

    public DateTimeOffset? LastChecked => LoadState().LastChecked;

    public bool IsChecking { get; private set; }

    /// <summary>Raised after every check (automatic or manual) and when a check starts.</summary>
    public event EventHandler<UpdateCheckResult?>? Changed;

    /// <summary>Checks 30 seconds after start (or right after the first-run step), then every 24 hours.</summary>
    public void Start()
    {
        _settings.Changed += (_, s) =>
        {
            if (s.FirstRunCompleted && s.AllowUpdateCheck && LastResult is null) _ = CheckAsync(manual: false);
        };
        _timer = new Timer(_ => _ = CheckAsync(manual: false), null, TimeSpan.FromSeconds(30), DefaultInterval);
    }

    public async Task<UpdateCheckResult> CheckAsync(bool manual, CancellationToken cancellationToken = default)
    {
        var s = _settings.Current;
        if (!s.AllowUpdateCheck || !s.FirstRunCompleted) return Publish(new UpdateCheckResult(UpdateCheckOutcome.Disabled));
        if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false)) return LastResult ?? new UpdateCheckResult(UpdateCheckOutcome.UpToDate);
        IsChecking = true;
        Changed?.Invoke(this, LastResult);
        try
        {
            var result = await CheckCoreAsync(manual, s, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("Update check: {Outcome} {Version} {Reason}", result.Outcome, result.Manifest?.Version, result.Reason);
            return Publish(result);
        }
        finally
        {
            IsChecking = false;
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _gate.Dispose();
    }

    /// <summary>The newest non-draft release above <paramref name="current"/> that carries a manifest and its signature.</summary>
    public static ReleaseInfo? PickRelease(IEnumerable<ReleaseInfo> releases, SemVersion current, bool includeBeta)
    {
        includeBeta |= current.Major == 0 || current.IsPreRelease;
        ReleaseInfo? best = null;
        SemVersion? bestVersion = null;
        foreach (var r in releases)
        {
            if (r.Draft || (r.Prerelease && !includeBeta)) continue;
            if (!SemVersion.TryParse(r.Tag, out var v) || v <= current) continue;
            if (v.IsPreRelease && !includeBeta) continue;
            if (!r.Assets.ContainsKey(ReleaseInfo.ManifestAsset) || !r.Assets.ContainsKey(ReleaseInfo.SignatureAsset)) continue;
            if (bestVersion is null || v > bestVersion)
            {
                best = r;
                bestVersion = v;
            }
        }

        return best;
    }

    public static IReadOnlyList<ReleaseInfo> ParseReleases(string json)
    {
        var list = new List<ReleaseInfo>();
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;
        foreach (var r in doc.RootElement.EnumerateArray())
        {
            if (!r.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String) continue;
            var assets = new Dictionary<string, string>(StringComparer.Ordinal);
            if (r.TryGetProperty("assets", out var a) && a.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in a.EnumerateArray())
                {
                    if (asset.TryGetProperty("name", out var n) && asset.TryGetProperty("browser_download_url", out var u)
                        && n.GetString() is { } name && u.GetString() is { } url)
                    {
                        assets[name] = url;
                    }
                }
            }

            list.Add(new ReleaseInfo(tag.GetString()!, Bool(r, "draft"), Bool(r, "prerelease"), assets));
        }

        return list;
    }

    private static bool Bool(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    private async Task<UpdateCheckResult> CheckCoreAsync(bool manual, AppSettings s, CancellationToken ct)
    {
        var state = LoadState();
        string body;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _api);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
            if (state.ETag is not null && state.Body is not null) request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(state.ETag));
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            using var response = await _http.SendAsync(request, timeout.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotModified && state.Body is not null)
            {
                body = state.Body;
            }
            else if (response.IsSuccessStatusCode)
            {
                body = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
                state.ETag = response.Headers.ETag?.ToString();
                state.Body = body;
            }
            else
            {
                // 403/429: rate limited. Try again at the next interval.
                return new UpdateCheckResult(UpdateCheckOutcome.Unreachable, Reason: $"HTTP {(int)response.StatusCode}");
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return new UpdateCheckResult(UpdateCheckOutcome.Unreachable, Reason: ex.Message);
        }

        state.LastChecked = DateTimeOffset.Now;
        SaveState(state);

        ReleaseInfo? release;
        try
        {
            release = PickRelease(ParseReleases(body), Current, s.IncludeBetaUpdates);
        }
        catch (JsonException)
        {
            return new UpdateCheckResult(UpdateCheckOutcome.Rejected, Reason: "releases json");
        }

        if (release is null) return new UpdateCheckResult(UpdateCheckOutcome.UpToDate);

        var manifestUrl = release.Assets[ReleaseInfo.ManifestAsset];
        var sigUrl = release.Assets[ReleaseInfo.SignatureAsset];
        if (!manifestUrl.StartsWith(UpdateManifest.AllowedUrlPrefix, StringComparison.Ordinal)
            || !sigUrl.StartsWith(UpdateManifest.AllowedUrlPrefix, StringComparison.Ordinal))
        {
            return new UpdateCheckResult(UpdateCheckOutcome.Rejected, Reason: "manifest url");
        }

        byte[] json;
        string sig;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            json = await _http.GetByteArrayAsync(manifestUrl, timeout.Token).ConfigureAwait(false);
            if (json.Length > 256 * 1024) return new UpdateCheckResult(UpdateCheckOutcome.Rejected, Reason: "manifest size");
            sig = await _http.GetStringAsync(sigUrl, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return new UpdateCheckResult(UpdateCheckOutcome.Unreachable, Reason: ex.Message);
        }

        return Evaluate(json, sig, release.Tag, manual, s);
    }

    /// <summary>Signature, then the manifest must describe exactly the release it came from and be newer than us.</summary>
    internal UpdateCheckResult Evaluate(byte[] json, string sig, string tag, bool manual, AppSettings s)
    {
        var manifest = UpdateManifest.TryLoad(json, sig, _verifier, out var reason);
        if (manifest is null) return new UpdateCheckResult(UpdateCheckOutcome.Rejected, Reason: reason);
        var version = manifest.ParsedVersion;
        if (version != SemVersion.Parse(tag)) return new UpdateCheckResult(UpdateCheckOutcome.Rejected, Reason: "tag mismatch");
        if (version <= Current) return new UpdateCheckResult(UpdateCheckOutcome.UpToDate);

        // GitHub's prerelease flag is not signed: the stable channel also requires the signed manifest to say so.
        var beta = s.IncludeBetaUpdates || Current.Major == 0 || Current.IsPreRelease;
        if (!beta && (manifest.Channel != "stable" || version.IsPreRelease)) return new UpdateCheckResult(UpdateCheckOutcome.UpToDate);
        var tagPrefix = $"{UpdateManifest.AllowedUrlPrefix}v{version}/";
        if (manifest.Assets.Any(a => !a.Url.StartsWith(tagPrefix, StringComparison.Ordinal)))
        {
            return new UpdateCheckResult(UpdateCheckOutcome.Rejected, Reason: "asset from another release");
        }

        if (!manual && s.SkippedUpdateVersion == manifest.Version) return new UpdateCheckResult(UpdateCheckOutcome.UpToDate, Reason: "skipped");
        var manualOnly = manifest.MinUpgradeFrom is not null && Current < SemVersion.Parse(manifest.MinUpgradeFrom);
        return new UpdateCheckResult(UpdateCheckOutcome.Available, manifest, manualOnly);
    }

    /// <summary>Debug screenshots only: shows a result without asking GitHub.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public void ShowForPreview(UpdateCheckResult result) => Publish(result);

    private UpdateCheckResult Publish(UpdateCheckResult result)
    {
        // A failed check keeps the last good answer visible (an offline laptop still shows the update it found).
        if (!(result.Outcome == UpdateCheckOutcome.Unreachable && LastResult?.Outcome == UpdateCheckOutcome.Available)) LastResult = result;
        Changed?.Invoke(this, result);
        return result;
    }

    private sealed class CheckState
    {
        public DateTimeOffset? LastChecked { get; set; }

        public string? ETag { get; set; }

        public string? Body { get; set; }
    }

    private CheckState LoadState()
    {
        try
        {
            if (File.Exists(_statePath)) return JsonSerializer.Deserialize<CheckState>(File.ReadAllText(_statePath), AtomicFile.JsonOptions) ?? new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogInformation("Update check state ignored: {Reason}", ex.Message);
        }

        return new();
    }

    private void SaveState(CheckState state)
    {
        try
        {
            AtomicFile.WriteAllText(_statePath, JsonSerializer.Serialize(state, AtomicFile.JsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Cannot save the update check state");
        }
    }
}

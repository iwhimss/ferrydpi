using System.Text;
using Ferrydpi.Core.Common;
using Ferrydpi.Core.Security;
using Ferrydpi.Core.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Strategies;

public enum RefreshOutcome { Updated, UpToDate, Disabled, Unreachable, Rejected }

/// <summary>
/// Keeps the strategy list current without a new app release. Order of trust: a verified remote list,
/// then a verified cached list, then the built-in list. Every candidate is checked in this order:
/// Ed25519 signature over the exact bytes, schema, list version newer than the current one (no
/// rollback), minimum app version.
/// </summary>
public sealed class RemoteStrategySource : IDisposable
{
    public static readonly IReadOnlyList<Uri> DefaultSources =
    [
        new("https://raw.githubusercontent.com/iwhimss/ferrydpi/main/strategies/strategies.json"),
        new("https://cdn.jsdelivr.net/gh/iwhimss/ferrydpi@main/strategies/strategies.json"),
    ];

    public static readonly TimeSpan DefaultInterval = TimeSpan.FromHours(12);

    private readonly HttpClient _http;
    private readonly StrategyCatalog _catalog;
    private readonly SignatureVerifier _verifier;
    private readonly SettingsStore _settings;
    private readonly string _cachePath;
    private readonly IReadOnlyList<Uri> _sources;
    private readonly TimeSpan _interval;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Timer? _timer;

    public RemoteStrategySource(
        HttpClient http,
        StrategyCatalog catalog,
        SignatureVerifier verifier,
        SettingsStore settings,
        string cachePath,
        ILogger<RemoteStrategySource>? logger = null,
        IReadOnlyList<Uri>? sources = null,
        TimeSpan? interval = null)
    {
        _http = http;
        _catalog = catalog;
        _verifier = verifier;
        _settings = settings;
        _cachePath = cachePath;
        _sources = sources ?? DefaultSources;
        _interval = interval ?? DefaultInterval;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    public DateTimeOffset? LastChecked { get; private set; }

    /// <summary>Loads the cached list if it still verifies and is newer than the built-in one.</summary>
    public void LoadCache()
    {
        try
        {
            if (!File.Exists(_cachePath) || !File.Exists(_cachePath + ".sig")) return;
            var bytes = File.ReadAllBytes(_cachePath);
            var reason = Accept(bytes, File.ReadAllText(_cachePath + ".sig"), "cache");
            if (reason is not null) _logger.LogInformation("Cached strategy list not used: {Reason}", reason);
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "Cannot read the cached strategy list");
        }
    }

    /// <summary>Loads the cache, then checks now and every 12 hours (when the setting allows).</summary>
    public void Start()
    {
        LoadCache();
        _settings.Changed += (_, s) =>
        {
            // First check right after the user finishes the first-run privacy step or turns updates on.
            if (s.FirstRunCompleted && s.AllowStrategyUpdates && LastChecked is null) _ = RefreshAsync();
        };
        _timer = new Timer(_ => _ = RefreshAsync(), null, TimeSpan.FromSeconds(10), _interval);
    }

    public async Task<RefreshOutcome> RefreshAsync(CancellationToken cancellationToken = default)
    {
        // Nothing leaves the machine before the first-run privacy step, or when the user turned it off.
        if (!_settings.Current.AllowStrategyUpdates || !_settings.Current.FirstRunCompleted) return RefreshOutcome.Disabled;
        if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false)) return RefreshOutcome.UpToDate;
        try
        {
            var rejected = false;
            foreach (var source in _sources)
            {
                byte[] json;
                string signature;
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    timeout.CancelAfter(TimeSpan.FromSeconds(15));
                    json = await _http.GetByteArrayAsync(source, timeout.Token).ConfigureAwait(false);
                    signature = await _http.GetStringAsync(new Uri(source + ".sig"), timeout.Token).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
                {
                    _logger.LogInformation("Strategy list source {Host} unreachable: {Reason}", source.Host, ex.Message);
                    continue;
                }

                LastChecked = DateTimeOffset.Now;
                var reason = Accept(json, signature, source.Host);
                if (reason is null)
                {
                    TryCache(json, signature);
                    return RefreshOutcome.Updated;
                }

                if (reason.StartsWith("not newer", StringComparison.Ordinal)) return RefreshOutcome.UpToDate;
                _logger.LogWarning("Strategy list from {Host} rejected: {Reason}", source.Host, reason);
                rejected = true;
            }

            return rejected ? RefreshOutcome.Rejected : RefreshOutcome.Unreachable;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _timer?.Dispose();
        _gate.Dispose();
    }

    /// <summary>Returns null when the list was verified and loaded, otherwise why not.</summary>
    private string? Accept(byte[] json, string signature, string source)
    {
        if (!_verifier.Verify(json, signature)) return "signature does not verify";

        string text;
        try
        {
            text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(json);
        }
        catch (DecoderFallbackException)
        {
            return "not UTF-8";
        }

        var reason = _catalog.TryLoadNewer(text, source);
        return reason is not null && reason.Contains("is not newer", StringComparison.Ordinal) ? "not newer: " + reason : reason;
    }

    private void TryCache(byte[] json, string signature)
    {
        try
        {
            AtomicFile.WriteAllBytes(_cachePath, json);
            AtomicFile.WriteAllText(_cachePath + ".sig", signature);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Cannot cache the strategy list");
        }
    }
}

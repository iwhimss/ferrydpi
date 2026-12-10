using System.Net.NetworkInformation;
using System.Text.Json;
using Ferrydpi.Core.Common;
using Ferrydpi.Core.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Network;

public sealed class OperatorInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>Matches strategy tags.</summary>
    public string Tag { get; set; } = string.Empty;

    public List<string> Asns { get; set; } = new();
}

public sealed record AsnInfo(string Asn, OperatorInfo? Operator)
{
    /// <summary>"Türk Telekom" or "AS12345" for operators we do not list.</summary>
    public string DisplayName => Operator?.Name ?? $"AS{Asn}";
}

/// <summary>Known Turkish operators by ASN (embedded Data/operators.json).</summary>
public sealed class OperatorCatalog
{
    private readonly List<OperatorInfo> _operators;

    public OperatorCatalog()
    {
        using var stream = typeof(OperatorCatalog).Assembly.GetManifestResourceStream("Ferrydpi.Core.operators.json")!;
        using var doc = JsonDocument.Parse(stream);
        _operators = doc.RootElement.GetProperty("operators").Deserialize<List<OperatorInfo>>(AtomicFile.JsonOptions) ?? new();
    }

    public IReadOnlyList<OperatorInfo> All => _operators;

    public OperatorInfo? ByAsn(string asn) => _operators.FirstOrDefault(o => o.Asns.Contains(asn.TrimStart('A', 'S', 'a', 's')));
}

/// <summary>
/// Finds the user's ASN with RIPEstat. The public IP is only held in memory for the second request;
/// it is never logged, cached or reported. Disabled entirely when the user turns ASN lookup off.
/// </summary>
public sealed class AsnResolver : IDisposable
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromHours(24);

    private readonly HttpClient _http;
    private readonly SettingsStore _settings;
    private readonly OperatorCatalog _operators;
    private readonly string _cachePath;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _networkChanged;

    public AsnResolver(HttpClient http, SettingsStore settings, OperatorCatalog operators, string cachePath, ILogger<AsnResolver>? logger = null, bool watchNetwork = true)
    {
        _http = http;
        _settings = settings;
        _operators = operators;
        _cachePath = cachePath;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        if (watchNetwork) NetworkChange.NetworkAddressChanged += OnNetworkChanged;
    }

    public event EventHandler? NetworkChanged;

    public AsnInfo? Current { get; private set; }

    public async Task<AsnInfo?> ResolveAsync(bool force = false, CancellationToken cancellationToken = default)
    {
        if (!_settings.Current.AllowAsnLookup)
        {
            Current = null;
            return null;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!force && !_networkChanged && AtomicFile.ReadJson<AsnCache>(_cachePath) is { } cache &&
                DateTimeOffset.UtcNow - cache.ResolvedAt < CacheLifetime)
            {
                return Current = new AsnInfo(cache.Asn, _operators.ByAsn(cache.Asn));
            }

            _networkChanged = false;
            var asn = await LookupAsync(cancellationToken).ConfigureAwait(false);
            if (asn is null) return Current;

            AtomicFile.WriteJson(_cachePath, new AsnCache { Asn = asn, ResolvedAt = DateTimeOffset.UtcNow });
            Current = new AsnInfo(asn, _operators.ByAsn(asn));
            _logger.LogInformation("Network operator: {Operator} (AS{Asn})", Current.DisplayName, asn);
            return Current;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException or KeyNotFoundException or InvalidOperationException)
        {
            _logger.LogWarning("ASN lookup failed: {Reason}", ex.GetType().Name);
            return Current;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => NetworkChange.NetworkAddressChanged -= OnNetworkChanged;

    private async Task<string?> LookupAsync(CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));

        using var me = JsonDocument.Parse(await _http.GetStringAsync("https://stat.ripe.net/data/whats-my-ip/data.json?sourceapp=ferrydpi", timeout.Token).ConfigureAwait(false));
        var ip = me.RootElement.GetProperty("data").GetProperty("ip").GetString();
        if (string.IsNullOrEmpty(ip) || !System.Net.IPAddress.TryParse(ip, out _)) return null;

        using var info = JsonDocument.Parse(await _http.GetStringAsync($"https://stat.ripe.net/data/network-info/data.json?sourceapp=ferrydpi&resource={Uri.EscapeDataString(ip)}", timeout.Token).ConfigureAwait(false));
        var asns = info.RootElement.GetProperty("data").GetProperty("asns");
        return asns.GetArrayLength() > 0 ? asns[0].GetString() : null;
    }

    private void OnNetworkChanged(object? sender, EventArgs e)
    {
        _networkChanged = true;
        NetworkChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class AsnCache
    {
        public string Asn { get; set; } = string.Empty;
        public DateTimeOffset ResolvedAt { get; set; }
    }
}

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Dns;

public interface IDnsResolver
{
    /// <summary>Answers a wire-format query. Never falls back to plain DNS: on failure the caller sends SERVFAIL.</summary>
    Task<byte[]> ResolveAsync(byte[] query, CancellationToken cancellationToken);
}

public sealed class DnsResolveException(string message) : Exception(message);

/// <summary>
/// RFC 8484 client. Connects to the provider's bootstrap addresses directly (no system DNS lookup, which may be
/// poisoned) while TLS still checks the provider's real host name. Tries the next provider when one fails.
/// </summary>
public sealed class DohResolver : IDnsResolver, IDisposable
{
    private readonly IReadOnlyList<(DohProvider Provider, HttpClient Http)> _chain;
    private readonly ILogger _logger;

    public DohResolver(IReadOnlyList<DohProvider> chain, ILogger<DohResolver>? logger = null, Func<DohProvider, HttpMessageHandler>? handlerFactory = null)
    {
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        _chain = chain.Select(p => (p, new HttpClient(handlerFactory?.Invoke(p) ?? BootstrapHandler(p), disposeHandler: true) { Timeout = TimeSpan.FromSeconds(5) })).ToList();
    }

    public IReadOnlyList<DohProvider> Providers => _chain.Select(c => c.Provider).ToList();

    public async Task<byte[]> ResolveAsync(byte[] query, CancellationToken cancellationToken)
    {
        foreach (var (provider, http) in _chain)
        {
            try
            {
                // RFC 8484 4.1: id 0 on the wire improves caching; the caller restores its own id.
                using var content = new ByteArrayContent(DnsMessage.WithId(query, 0));
                content.Headers.ContentType = new MediaTypeHeaderValue("application/dns-message");
                using var request = new HttpRequestMessage(HttpMethod.Post, provider.Uri) { Content = content };
                request.Headers.Accept.ParseAdd("application/dns-message");
                using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) throw new DnsResolveException($"HTTP {(int)response.StatusCode}");
                var body = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                if (body.Length < DnsMessage.HeaderLength || body.Length > 65535) throw new DnsResolveException("bad reply");
                return DnsMessage.WithId(body, DnsMessage.Id(query));
            }
            catch (Exception ex) when (ex is HttpRequestException or DnsResolveException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                _logger.LogInformation("DoH {Provider} failed: {Reason}", provider.Id, ex.Message);
            }
        }

        throw new DnsResolveException("all DoH providers failed");
    }

    public void Dispose()
    {
        foreach (var (_, http) in _chain) http.Dispose();
    }

    private static SocketsHttpHandler BootstrapHandler(DohProvider provider)
    {
        var addresses = provider.BootstrapAddresses.ToArray();
        return new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = TimeSpan.FromSeconds(3),
            UseProxy = false,
            ConnectCallback = async (ctx, ct) =>
            {
                Exception? last = null;
                foreach (var ip in addresses)
                {
                    var socket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                    try
                    {
                        await socket.ConnectAsync(new IPEndPoint(ip, ctx.DnsEndPoint.Port), ct).ConfigureAwait(false);
                        return new NetworkStream(socket, ownsSocket: true);
                    }
                    catch (SocketException ex)
                    {
                        socket.Dispose();
                        last = ex;
                    }
                }

                throw new HttpRequestException("bootstrap addresses unreachable", last);
            },
        };
    }
}

/// <summary>Keeps answers for their TTL (clamped to 30 s – 1 h); errors and empty answers for 30 s at most.</summary>
public sealed class CachingResolver(IDnsResolver inner, Func<DateTimeOffset>? clock = null) : IDnsResolver
{
    public const int MaxEntries = 4096;
    private static readonly TimeSpan MinTtl = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan MaxTtl = TimeSpan.FromHours(1);
    private readonly ConcurrentDictionary<string, (byte[] Reply, DateTimeOffset Expires)> _cache = new(StringComparer.Ordinal);
    private readonly Func<DateTimeOffset> _now = clock ?? (() => DateTimeOffset.UtcNow);

    public int Count => _cache.Count;

    public async Task<byte[]> ResolveAsync(byte[] query, CancellationToken cancellationToken)
    {
        var key = DnsMessage.QuestionKey(query);
        if (key is not null && _cache.TryGetValue(key, out var hit) && hit.Expires > _now())
        {
            return DnsMessage.WithId(hit.Reply, DnsMessage.Id(query));
        }

        var reply = await inner.ResolveAsync(query, cancellationToken).ConfigureAwait(false);
        if (key is not null)
        {
            var ttl = DnsMessage.MinTtl(reply) is { } t ? TimeSpan.FromSeconds(t) : MinTtl;
            if (DnsMessage.ResponseCode(reply) != 0) ttl = MinTtl;
            ttl = ttl < MinTtl ? MinTtl : ttl > MaxTtl ? MaxTtl : ttl;
            if (_cache.Count >= MaxEntries) _cache.Clear();
            _cache[key] = (reply, _now() + ttl);
        }

        return reply;
    }

    public void Clear() => _cache.Clear();
}

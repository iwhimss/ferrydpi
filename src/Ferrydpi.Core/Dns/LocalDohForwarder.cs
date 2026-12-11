using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Dns;

public sealed class DnsPortInUseException(IPEndPoint endpoint, Exception inner)
    : Exception($"{endpoint} is already used by another program", inner)
{
    public IPEndPoint Endpoint { get; } = endpoint;
}

/// <summary>
/// Windows 10 path (no built-in DoH): a DNS server on loopback only (127.0.0.1 and ::1, UDP and TCP) that answers
/// through DoH. Failures answer SERVFAIL; it never forwards to plain DNS, which could bring back a poisoned answer.
/// </summary>
public sealed class LocalDohForwarder : IAsyncDisposable
{
    private readonly IDnsResolver _resolver;
    private readonly int _port;
    private readonly ILogger _logger;
    private readonly List<Socket> _udp = new();
    private readonly List<TcpListener> _tcp = new();
    private CancellationTokenSource? _cts;
    private readonly List<Task> _loops = new();

    public LocalDohForwarder(IDnsResolver resolver, int port = 53, ILogger<LocalDohForwarder>? logger = null)
    {
        _resolver = resolver;
        _port = port;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    public bool IsRunning => _cts is not null;

    public IReadOnlyList<IPEndPoint> Endpoints { get; private set; } = [];

    /// <summary>Binds every loopback socket first; if any is taken nothing stays open and <see cref="DnsPortInUseException"/> is thrown.</summary>
    public void Start(bool includeIpv6 = true)
    {
        if (_cts is not null) return;
        var endpoints = new List<IPEndPoint> { new(IPAddress.Loopback, _port) };
        if (includeIpv6 && Socket.OSSupportsIPv6) endpoints.Add(new IPEndPoint(IPAddress.IPv6Loopback, _port));
        try
        {
            foreach (var ep in endpoints)
            {
                var udp = new Socket(ep.AddressFamily, SocketType.Dgram, ProtocolType.Udp) { ExclusiveAddressUse = true };
                try
                {
                    udp.Bind(ep);
                }
                catch (SocketException ex)
                {
                    udp.Dispose();
                    throw new DnsPortInUseException(ep, ex);
                }

                _udp.Add(udp);
                var tcp = new TcpListener(ep) { ExclusiveAddressUse = true };
                try
                {
                    tcp.Start();
                }
                catch (SocketException ex)
                {
                    throw new DnsPortInUseException(ep, ex);
                }

                _tcp.Add(tcp);
            }
        }
        catch
        {
            CloseSockets();
            throw;
        }

        Endpoints = endpoints;
        _cts = new CancellationTokenSource();
        foreach (var u in _udp) _loops.Add(Task.Run(() => UdpLoopAsync(u, _cts.Token)));
        foreach (var t in _tcp) _loops.Add(Task.Run(() => TcpLoopAsync(t, _cts.Token)));
        _logger.LogInformation("Local DoH forwarder listening on {Endpoints}", string.Join(", ", endpoints));
    }

    public async Task StopAsync()
    {
        if (_cts is null) return;
        await _cts.CancelAsync().ConfigureAwait(false);
        CloseSockets();
        try
        {
            await Task.WhenAll(_loops).WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or TimeoutException or SocketException or ObjectDisposedException)
        {
        }

        _loops.Clear();
        _cts.Dispose();
        _cts = null;
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    /// <summary>Resolves one query; any failure becomes SERVFAIL with the query's id.</summary>
    internal async Task<byte[]?> AnswerAsync(byte[] query, CancellationToken ct)
    {
        if (!DnsMessage.IsQuery(query)) return null; // not a query: drop
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            return await _resolver.ResolveAsync(query, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is DnsResolveException or OperationCanceledException or HttpRequestException)
        {
            return DnsMessage.Error(query);
        }
    }

    private async Task UdpLoopAsync(Socket socket, CancellationToken ct)
    {
        var buffer = new byte[DnsMessage.MaxUdpLength];
        var any = socket.AddressFamily == AddressFamily.InterNetwork ? new IPEndPoint(IPAddress.Any, 0) : new IPEndPoint(IPAddress.IPv6Any, 0);
        while (!ct.IsCancellationRequested)
        {
            SocketReceiveFromResult r;
            try
            {
                r = await socket.ReceiveFromAsync(buffer, SocketFlags.None, any, ct).ConfigureAwait(false);
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionReset)
            {
                continue; // ICMP port unreachable from an earlier reply
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            var query = buffer.AsSpan(0, r.ReceivedBytes).ToArray();
            var client = r.RemoteEndPoint;
            _ = Task.Run(async () =>
            {
                var reply = await AnswerAsync(query, ct).ConfigureAwait(false);
                if (reply is null) return;
                if (reply.Length > 512 && reply.Length > MaxUdpPayload(query))
                {
                    reply = Truncated(query);
                }

                try
                {
                    await socket.SendToAsync(reply, SocketFlags.None, client, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is SocketException or ObjectDisposedException or OperationCanceledException)
                {
                }
            }, ct);
        }
    }

    private async Task TcpLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException or InvalidOperationException)
            {
                return;
            }

            _ = Task.Run(async () =>
            {
                using (client)
                {
                    try
                    {
                        var stream = client.GetStream();
                        var len = new byte[2];
                        while (!ct.IsCancellationRequested)
                        {
                            await stream.ReadExactlyAsync(len, ct).ConfigureAwait(false);
                            var query = new byte[BinaryPrimitives.ReadUInt16BigEndian(len)];
                            await stream.ReadExactlyAsync(query, ct).ConfigureAwait(false);
                            var reply = await AnswerAsync(query, ct).ConfigureAwait(false);
                            if (reply is null) return;
                            var framed = new byte[reply.Length + 2];
                            BinaryPrimitives.WriteUInt16BigEndian(framed, (ushort)reply.Length);
                            reply.CopyTo(framed, 2);
                            await stream.WriteAsync(framed, ct).ConfigureAwait(false);
                        }
                    }
                    catch (Exception ex) when (ex is IOException or EndOfStreamException or OperationCanceledException or SocketException or ObjectDisposedException)
                    {
                    }
                }
            }, ct);
        }
    }

    /// <summary>EDNS0 payload size the client advertised (OPT record), else 512.</summary>
    private static int MaxUdpPayload(byte[] query)
    {
        // OPT is the last additional record: name 0, type 41, then class = payload size.
        for (var i = query.Length - 11; i >= DnsMessage.HeaderLength; i--)
        {
            if (query[i] == 0 && query[i + 1] == 0 && query[i + 2] == 41) return Math.Max(512, (int)BinaryPrimitives.ReadUInt16BigEndian(query.AsSpan(i + 3)));
        }

        return 512;
    }

    /// <summary>TC=1 so the client retries over TCP.</summary>
    private static byte[] Truncated(byte[] query)
    {
        var reply = DnsMessage.Error(query, rcode: 0);
        reply[2] |= 0x02;
        return reply;
    }

    private void CloseSockets()
    {
        foreach (var u in _udp) u.Dispose();
        foreach (var t in _tcp) t.Stop();
        _udp.Clear();
        _tcp.Clear();
    }
}

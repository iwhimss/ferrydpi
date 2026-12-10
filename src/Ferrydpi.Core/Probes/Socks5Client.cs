using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Ferrydpi.Core.Probes;

/// <summary>
/// Minimal SOCKS5 CONNECT client (RFC 1928, no authentication, domain-name addressing so the proxy
/// resolves the name). Used by probes that need a raw stream through ByeDPI.
/// </summary>
public static class Socks5Client
{
    public static async Task<Stream> ConnectAsync(IPEndPoint proxy, string host, int port, CancellationToken cancellationToken)
    {
        var hostBytes = Encoding.ASCII.GetBytes(host);
        if (hostBytes.Length is 0 or > 255) throw new ArgumentException("Host name length must be 1..255", nameof(host));

        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(proxy, cancellationToken).ConfigureAwait(false);
            var stream = client.GetStream();

            // Greeting: version 5, one method, "no authentication".
            await stream.WriteAsync(new byte[] { 5, 1, 0 }, cancellationToken).ConfigureAwait(false);
            var choice = await ReadExactly(stream, 2, cancellationToken).ConfigureAwait(false);
            if (choice[0] != 5 || choice[1] != 0) throw new IOException("SOCKS5 proxy refused the no-authentication method");

            // CONNECT request with a domain name.
            var request = new byte[7 + hostBytes.Length];
            request[0] = 5;
            request[1] = 1;
            request[2] = 0;
            request[3] = 3;
            request[4] = (byte)hostBytes.Length;
            hostBytes.CopyTo(request, 5);
            request[^2] = (byte)(port >> 8);
            request[^1] = (byte)port;
            await stream.WriteAsync(request, cancellationToken).ConfigureAwait(false);

            var head = await ReadExactly(stream, 4, cancellationToken).ConfigureAwait(false);
            if (head[0] != 5) throw new IOException("Invalid SOCKS5 reply");
            if (head[1] != 0) throw ReplyError(head[1]);

            // Skip the bound address.
            var addressLength = head[3] switch
            {
                1 => 4,
                4 => 16,
                3 => (await ReadExactly(stream, 1, cancellationToken).ConfigureAwait(false))[0],
                _ => throw new IOException("Invalid SOCKS5 address type"),
            };
            await ReadExactly(stream, addressLength + 2, cancellationToken).ConfigureAwait(false);
            return new OwnedNetworkStream(client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>Maps SOCKS5 reply codes to socket errors so probe failure reasons stay comparable.</summary>
    private static SocketException ReplyError(byte code) => new(code switch
    {
        3 => (int)SocketError.NetworkUnreachable,
        4 => (int)SocketError.HostUnreachable,
        5 => (int)SocketError.ConnectionRefused,
        6 => (int)SocketError.TimedOut,
        _ => (int)SocketError.SocketError,
    });

    private static async Task<byte[]> ReadExactly(Stream stream, int count, CancellationToken ct)
    {
        var buffer = new byte[count];
        await stream.ReadExactlyAsync(buffer, ct).ConfigureAwait(false);
        return buffer;
    }

}

/// <summary>NetworkStream that also disposes its TcpClient.</summary>
internal sealed class OwnedNetworkStream(TcpClient client) : NetworkStream(client.Client, ownsSocket: true)
{
    protected override void Dispose(bool disposing)
    {
        if (disposing) client.Dispose();
        base.Dispose(disposing);
    }
}

using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Authentication;
using System.Text;
using Ferrydpi.Core.Profiles;

namespace Ferrydpi.Core.Probes;

public enum ProbeKind { Dns, Tls, Https, Gateway, Voice }

public enum ProbeOutcome { Passed, Failed, Inconclusive }

public sealed record ProbeResult(ProbeKind Kind, ProbeOutcome Outcome, TimeSpan Duration, string Reason, string? Target = null)
{
    public bool Passed => Outcome == ProbeOutcome.Passed;

    public override string ToString() => $"{Kind}:{Outcome}({Reason}, {Duration.TotalMilliseconds:0} ms)";
}

public sealed class ProbeContext
{
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Local SOCKS5 proxy (ByeDPI). Null means direct connections.</summary>
    public IPEndPoint? Socks5 { get; init; }

    public IWebProxy? Proxy => Socks5 is null ? null : new WebProxy($"socks5://{Socks5}");

    /// <summary>Opens a TCP stream to host:port, through the SOCKS5 proxy when one is set.</summary>
    public async Task<Stream> ConnectAsync(string host, int port, CancellationToken cancellationToken)
    {
        if (Socks5 is null)
        {
            var direct = new TcpClient();
            try
            {
                await direct.ConnectAsync(host, port, cancellationToken).ConfigureAwait(false);
                return new OwnedNetworkStream(direct);
            }
            catch
            {
                direct.Dispose();
                throw;
            }
        }

        return await Socks5Client.ConnectAsync(Socks5, host, port, cancellationToken).ConfigureAwait(false);
    }
}

public interface IProbe
{
    ProbeKind Kind { get; }

    /// <summary>True if the probe applies to this profile.</summary>
    bool AppliesTo(Profile profile);

    Task<ProbeResult> RunAsync(Profile profile, ProbeContext context, CancellationToken cancellationToken);
}

/// <summary>Helpers shared by the probes: timeout, timing and failure classification.</summary>
internal static class ProbeRunner
{
    public static async Task<ProbeResult> Run(ProbeKind kind, string? target, ProbeContext context, CancellationToken outer, Func<CancellationToken, Task<(ProbeOutcome, string)>> body)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(outer);
        cts.CancelAfter(context.Timeout);
        var sw = Stopwatch.StartNew();
        try
        {
            var (outcome, reason) = await body(cts.Token).ConfigureAwait(false);
            return new ProbeResult(kind, outcome, sw.Elapsed, reason, target);
        }
        catch (OperationCanceledException) when (!outer.IsCancellationRequested)
        {
            return new ProbeResult(kind, ProbeOutcome.Failed, sw.Elapsed, "timeout", target);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new ProbeResult(kind, ProbeOutcome.Failed, sw.Elapsed, Classify(ex), target);
        }
    }

    public static string Classify(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
        {
            switch (e)
            {
                case SocketException { SocketErrorCode: SocketError.ConnectionReset }:
                    return "reset";
                case SocketException { SocketErrorCode: SocketError.TimedOut }:
                    return "timeout";
                case SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData }:
                    return "dns";
                case SocketException { SocketErrorCode: SocketError.ConnectionRefused }:
                    return "refused";
                case AuthenticationException:
                    return "tls";
                case IOException io when io.Message.Contains("forcibly closed", StringComparison.OrdinalIgnoreCase):
                    return "reset";
            }
        }

        return ex is IOException or WebSocketException or HttpRequestException ? "reset" : "error";
    }
}

/// <summary>TCP connect + TLS handshake with the correct SNI. DPI usually resets or stalls here.</summary>
public sealed class TlsProbe : IProbe
{
    public ProbeKind Kind => ProbeKind.Tls;

    public bool AppliesTo(Profile profile) => profile.Tests.TlsHosts.Count > 0;

    public async Task<ProbeResult> RunAsync(Profile profile, ProbeContext context, CancellationToken cancellationToken)
    {
        var tasks = profile.Tests.TlsHosts.Select(h => One(h, context, cancellationToken)).ToList();
        var results = await Task.WhenAll(tasks).ConfigureAwait(false);
        var failed = results.FirstOrDefault(r => !r.Passed);
        return failed ?? results.MaxBy(r => r.Duration)!;
    }

    private static Task<ProbeResult> One(string host, ProbeContext context, CancellationToken ct) =>
        ProbeRunner.Run(ProbeKind.Tls, host, context, ct, async token =>
        {
            await using var stream = await context.ConnectAsync(host, 443, token).ConfigureAwait(false);
            await using var ssl = new SslStream(stream, false);
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, token).ConfigureAwait(false);
            return (ProbeOutcome.Passed, "ok");
        });
}

/// <summary>HTTPS GET that must return 200 with an expected body fragment (guards against block pages).</summary>
public sealed class HttpsProbe : IProbe
{
    public ProbeKind Kind => ProbeKind.Https;

    public bool AppliesTo(Profile profile) => profile.Tests.HttpsUrl is not null;

    public Task<ProbeResult> RunAsync(Profile profile, ProbeContext context, CancellationToken cancellationToken) =>
        ProbeRunner.Run(ProbeKind.Https, profile.Tests.HttpsUrl, context, cancellationToken, async token =>
        {
            using var handler = new SocketsHttpHandler
            {
                Proxy = context.Proxy,
                UseProxy = context.Proxy is not null,
                AllowAutoRedirect = false,
                PooledConnectionLifetime = TimeSpan.Zero,
            };
            using var http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Ferrydpi-Probe/1");
            using var response = await http.GetAsync(profile.Tests.HttpsUrl, token).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK) return (ProbeOutcome.Failed, $"http-{(int)response.StatusCode}");
            var body = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            return profile.Tests.HttpsExpect is { } expect && !body.Contains(expect, StringComparison.Ordinal)
                ? (ProbeOutcome.Failed, "unexpected-body")
                : (ProbeOutcome.Passed, "ok");
        });
}

/// <summary>Discord gateway: the server sends Hello (op 10) before any login. Then we close.</summary>
public sealed class GatewayProbe : IProbe
{
    public ProbeKind Kind => ProbeKind.Gateway;

    public bool AppliesTo(Profile profile) => profile.Tests.GatewayUrl is not null;

    public Task<ProbeResult> RunAsync(Profile profile, ProbeContext context, CancellationToken cancellationToken) =>
        ProbeRunner.Run(ProbeKind.Gateway, profile.Tests.GatewayUrl, context, cancellationToken, async token =>
        {
            using var ws = new ClientWebSocket();
            if (context.Proxy is not null) ws.Options.Proxy = context.Proxy;
            else ws.Options.Proxy = null;
            await ws.ConnectAsync(new Uri(profile.Tests.GatewayUrl!), token).ConfigureAwait(false);
            var buffer = new byte[8192];
            var sb = new StringBuilder();
            WebSocketReceiveResult r;
            do
            {
                r = await ws.ReceiveAsync(buffer, token).ConfigureAwait(false);
                sb.Append(Encoding.UTF8.GetString(buffer, 0, r.Count));
            }
            while (!r.EndOfMessage && sb.Length < 65536);

            try
            {
                await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None).ConfigureAwait(false);
            }
            catch (WebSocketException)
            {
            }

            var text = sb.ToString().Replace(" ", string.Empty, StringComparison.Ordinal);
            return text.Contains("\"op\":10", StringComparison.Ordinal) ? (ProbeOutcome.Passed, "hello") : (ProbeOutcome.Failed, "no-hello");
        });
}

/// <summary>
/// Discord voice cannot be verified without a logged-in session: voice server address and SSRC
/// come from the authenticated voice gateway. The probe therefore reports Inconclusive and the UI
/// asks the user to confirm in Discord (decision 2026-12-10).
/// </summary>
public sealed class VoiceProbe : IProbe
{
    public ProbeKind Kind => ProbeKind.Voice;

    public bool AppliesTo(Profile profile) => profile.Tests.HasVoice;

    public Task<ProbeResult> RunAsync(Profile profile, ProbeContext context, CancellationToken cancellationToken) =>
        Task.FromResult(new ProbeResult(ProbeKind.Voice, ProbeOutcome.Inconclusive, TimeSpan.Zero, "needs-user-confirmation"));
}

/// <summary>
/// Information only: compares system DNS answers with known block / poisoning answers. When the system gives no
/// answer, a DoH lookup (if allowed in Settings) tells "blocked by DNS" apart from "name does not exist".
/// </summary>
public sealed class DnsProbe(Dns.IDnsResolver? doh = null, Func<bool>? dohAllowed = null) : IProbe
{
    // Known Turkish block-page / sinkhole answers. Extend via remote list later.
    private static readonly HashSet<string> KnownBlockAnswers = ["195.175.254.2", "193.192.98.41", "0.0.0.0", "127.0.0.1"];

    public ProbeKind Kind => ProbeKind.Dns;

    public bool AppliesTo(Profile profile) => profile.Tests.TlsHosts.Count > 0;

    public Task<ProbeResult> RunAsync(Profile profile, ProbeContext context, CancellationToken cancellationToken)
    {
        var host = profile.Tests.TlsHosts[0];
        return ProbeRunner.Run(ProbeKind.Dns, host, context, cancellationToken, async token =>
        {
            IPAddress[] addresses;
            try
            {
                addresses = await System.Net.Dns.GetHostAddressesAsync(host, token).ConfigureAwait(false);
            }
            catch (SocketException)
            {
                addresses = [];
            }

            if (addresses.Any(IsSuspicious)) return (ProbeOutcome.Failed, "poisoned");
            if (addresses.Length > 0) return (ProbeOutcome.Passed, "ok");
            return await DohHasAnswerAsync(host, token).ConfigureAwait(false) ? (ProbeOutcome.Failed, "poisoned") : (ProbeOutcome.Failed, "no-answer");
        });
    }

    private async Task<bool> DohHasAnswerAsync(string host, CancellationToken token)
    {
        if (doh is null || dohAllowed?.Invoke() == false) return false;
        try
        {
            var reply = await doh.ResolveAsync(Dns.DnsMessage.Query((ushort)Random.Shared.Next(1, 65535), host), token).ConfigureAwait(false);
            return Dns.DnsMessage.ResponseCode(reply) == 0 && Dns.DnsMessage.Addresses(reply).Any(a => !IsSuspicious(a));
        }
        catch (Exception ex) when (ex is Dns.DnsResolveException or HttpRequestException or OperationCanceledException)
        {
            return false;
        }
    }

    internal static bool IsSuspicious(IPAddress address)
    {
        if (KnownBlockAnswers.Contains(address.ToString())) return true;
        if (IPAddress.IsLoopback(address)) return true;
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = address.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
    }
}

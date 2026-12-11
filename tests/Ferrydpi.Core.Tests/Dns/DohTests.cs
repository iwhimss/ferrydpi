using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Ferrydpi.Core.Dns;
using Ferrydpi.Core.Tests.Infrastructure;

namespace Ferrydpi.Core.Tests.Dns;

public class DohTests
{
    /// <summary>A reply to <paramref name="query"/> with one A record and the given TTL.</summary>
    internal static byte[] Answer(byte[] query, uint ttl, byte[]? address = null)
    {
        var reply = new byte[query.Length + 16];
        query.CopyTo(reply, 0);
        reply[2] = 0x81;
        reply[3] = 0x80;
        BinaryPrimitives.WriteUInt16BigEndian(reply.AsSpan(6), 1);
        var p = query.Length;
        reply[p] = 0xC0; reply[p + 1] = 12; // pointer to the question name
        BinaryPrimitives.WriteUInt16BigEndian(reply.AsSpan(p + 2), 1);
        BinaryPrimitives.WriteUInt16BigEndian(reply.AsSpan(p + 4), 1);
        BinaryPrimitives.WriteUInt32BigEndian(reply.AsSpan(p + 6), ttl);
        BinaryPrimitives.WriteUInt16BigEndian(reply.AsSpan(p + 10), 4);
        (address ?? [162, 159, 128, 233]).CopyTo(reply, p + 12);
        return reply;
    }

    internal sealed class FakeResolver(Func<byte[], byte[]> answer) : IDnsResolver
    {
        public int Calls;

        public Task<byte[]> ResolveAsync(byte[] query, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult(answer(query));
        }
    }

    [Fact]
    public void Embedded_providers_have_https_templates_and_a_fallback()
    {
        Assert.Contains(DohProvider.All, p => p.Id == "cloudflare");
        Assert.All(DohProvider.All, p => Assert.Equal("https", p.Uri.Scheme));
        Assert.Equal(["cloudflare", "quad9"], DohProvider.Chain(null).Select(p => p.Id));
        Assert.Equal(["quad9", "cloudflare"], DohProvider.Chain("quad9").Select(p => p.Id));
        Assert.Equal("cloudflare", DohProvider.Get("unknown").Id);
    }

    [Fact]
    public void Wire_format_question_ttl_and_servfail()
    {
        var q = DnsMessage.Query(0x1234, "Discord.com");
        Assert.True(DnsMessage.IsQuery(q));
        Assert.Equal("discord.com|1|1", DnsMessage.QuestionKey(q));

        var a = Answer(q, 300);
        Assert.False(DnsMessage.IsQuery(a));
        Assert.Equal(300u, DnsMessage.MinTtl(a));
        Assert.Equal(0, DnsMessage.ResponseCode(a));

        var fail = DnsMessage.Error(q);
        Assert.Equal(0x1234, DnsMessage.Id(fail));
        Assert.Equal(2, DnsMessage.ResponseCode(fail));
        Assert.Equal("discord.com|1|1", DnsMessage.QuestionKey(fail));
        Assert.Null(DnsMessage.QuestionKey([1, 2, 3]));
        Assert.Null(DnsMessage.MinTtl(q.AsSpan(0, 14)));
    }

    [Fact]
    public async Task Cache_follows_ttl_with_bounds_and_keeps_each_query_id()
    {
        var now = DateTimeOffset.UtcNow;
        var inner = new FakeResolver(q => Answer(q, 120));
        var cache = new CachingResolver(inner, () => now);

        var first = await cache.ResolveAsync(DnsMessage.Query(1, "discord.com"), default);
        var second = await cache.ResolveAsync(DnsMessage.Query(2, "DISCORD.com"), default);
        Assert.Equal(1, inner.Calls);
        Assert.Equal(1, DnsMessage.Id(first));
        Assert.Equal(2, DnsMessage.Id(second));

        now += TimeSpan.FromSeconds(121);
        await cache.ResolveAsync(DnsMessage.Query(3, "discord.com"), default);
        Assert.Equal(2, inner.Calls);

        // TTL 0 is kept for the 30 s minimum.
        var zero = new FakeResolver(q => Answer(q, 0));
        var c2 = new CachingResolver(zero, () => now);
        await c2.ResolveAsync(DnsMessage.Query(1, "a.com"), default);
        now += TimeSpan.FromSeconds(20);
        await c2.ResolveAsync(DnsMessage.Query(1, "a.com"), default);
        Assert.Equal(1, zero.Calls);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }

    [Fact]
    public async Task Resolver_posts_rfc8484_and_falls_back_to_the_next_provider()
    {
        var seen = new List<string>();
        using var resolver = new DohResolver(DohProvider.Chain("cloudflare"), handlerFactory: p => new StubHandler(req =>
        {
            seen.Add(p.Id);
            Assert.Equal(HttpMethod.Post, req.Method);
            Assert.Equal("application/dns-message", req.Content!.Headers.ContentType!.MediaType);
            var body = req.Content.ReadAsByteArrayAsync().Result;
            Assert.Equal(0, DnsMessage.Id(body));
            if (p.Id == "cloudflare") return new HttpResponseMessage(HttpStatusCode.BadGateway);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Answer(body, 60)) };
        }));

        var reply = await resolver.ResolveAsync(DnsMessage.Query(0x4242, "discord.com"), default);
        Assert.Equal(["cloudflare", "quad9"], seen);
        Assert.Equal(0x4242, DnsMessage.Id(reply));
    }

    [Fact]
    public async Task Resolver_throws_when_all_providers_fail_instead_of_using_plain_dns()
    {
        using var resolver = new DohResolver(DohProvider.Chain(null), handlerFactory: _ => new StubHandler(_ => throw new HttpRequestException("blocked")));
        await Assert.ThrowsAsync<DnsResolveException>(() => resolver.ResolveAsync(DnsMessage.Query(1, "discord.com"), default));
    }

    internal static int FreePort()
    {
        using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        s.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)s.LocalEndPoint!).Port;
        using var t = new TcpListener(IPAddress.Loopback, port);
        t.Start(); // also free for TCP
        t.Stop();
        return port;
    }

    [Fact]
    public async Task Forwarder_answers_over_udp_and_tcp_and_sends_servfail_on_failure()
    {
        var port = FreePort();
        var failing = false;
        var resolver = new FakeResolver(q => failing ? throw new DnsResolveException("down") : Answer(q, 60));
        await using var fwd = new LocalDohForwarder(resolver, port);
        fwd.Start(includeIpv6: false);

        using var udp = new UdpClient();
        udp.Client.ReceiveTimeout = 5000;
        var ep = new IPEndPoint(IPAddress.Loopback, port);
        await udp.SendAsync(DnsMessage.Query(0x0101, "discord.com"), ep);
        var r = await udp.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0x0101, DnsMessage.Id(r.Buffer));
        Assert.Equal(60u, DnsMessage.MinTtl(r.Buffer));

        failing = true;
        await udp.SendAsync(DnsMessage.Query(0x0202, "discord.com"), ep);
        r = await udp.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(2, DnsMessage.ResponseCode(r.Buffer));
        failing = false;

        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, port);
        var stream = tcp.GetStream();
        var q = DnsMessage.Query(0x0303, "gateway.discord.gg");
        var framed = new byte[q.Length + 2];
        BinaryPrimitives.WriteUInt16BigEndian(framed, (ushort)q.Length);
        q.CopyTo(framed, 2);
        await stream.WriteAsync(framed);
        var len = new byte[2];
        await stream.ReadExactlyAsync(len).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        var reply = new byte[BinaryPrimitives.ReadUInt16BigEndian(len)];
        await stream.ReadExactlyAsync(reply);
        Assert.Equal(0x0303, DnsMessage.Id(reply));
    }

    [Fact]
    public async Task Forwarder_reports_a_busy_port_and_leaves_nothing_open()
    {
        var port = FreePort();
        using var other = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ExclusiveAddressUse = true };
        other.Bind(new IPEndPoint(IPAddress.Loopback, port));

        await using var fwd = new LocalDohForwarder(new FakeResolver(q => q), port);
        var ex = Assert.Throws<DnsPortInUseException>(() => fwd.Start(includeIpv6: false));
        Assert.Equal(port, ex.Endpoint.Port);
        Assert.False(fwd.IsRunning);
    }

    internal sealed class FakeRunner : ICommandRunner
    {
        public readonly HashSet<string> Registered = new() { "1.1.1.1" }; // Windows ships this one
        public readonly List<string> Commands = new();

        public (int ExitCode, string Output) Run(string fileName, IReadOnlyList<string> arguments)
        {
            var line = string.Join(' ', arguments);
            Commands.Add(line);
            var server = arguments.First(a => a.StartsWith("server=", StringComparison.Ordinal))[7..];
            switch (arguments[1])
            {
                case "show": return (0, Registered.Contains(server) ? "DoH template: https://x" : "No entries");
                case "add": Registered.Add(server); return (0, "Ok.");
                case "delete": Registered.Remove(server); return (0, "Ok.");
                default: return (1, "?");
            }
        }
    }

    [Fact]
    public void Windows11_registration_adds_only_missing_entries_and_removes_only_those()
    {
        Assert.True(Win11NativeDoh.IsSupported(new Version(10, 0, 22621)));
        Assert.False(Win11NativeDoh.IsSupported(new Version(10, 0, 19045)));

        var runner = new FakeRunner();
        var native = new Win11NativeDoh(runner);
        var added = native.Register(DohProvider.Get("cloudflare"));

        Assert.DoesNotContain("1.1.1.1", added);
        Assert.Contains("1.0.0.1", added);
        Assert.Contains(runner.Commands, c => c.Contains("autoupgrade=yes") && c.Contains("udpfallback=no"));

        native.Unregister(added);
        Assert.Equal(["1.1.1.1"], runner.Registered);
    }

    internal sealed class FakeAdapters : IAdapterDns
    {
        public readonly List<string> Restored = new();
        public readonly Dictionary<string, (List<string> V4, List<string> V6)> Current = new();
        public string? Broken;
        public string? BrokenApply;

        public IReadOnlyList<string> EligibleAdapters() => Current.Keys.ToList();

        public AdapterDnsBackup Read(string interfaceId) =>
            Current.TryGetValue(interfaceId, out var c) ? new() { InterfaceId = interfaceId, Ipv4 = [.. c.V4], Ipv6 = [.. c.V6] } : new() { InterfaceId = interfaceId };

        public void Apply(string interfaceId, IReadOnlyList<string> ipv4, IReadOnlyList<string> ipv6)
        {
            if (interfaceId == BrokenApply) throw new InvalidOperationException("netsh failed");
            Current[interfaceId] = ([.. ipv4], [.. ipv6]);
        }

        public void Restore(AdapterDnsBackup backup)
        {
            if (backup.InterfaceId == Broken) throw new InvalidOperationException("adapter busy");
            Restored.Add(backup.InterfaceId);
            Current[backup.InterfaceId] = ([.. backup.Ipv4], [.. backup.Ipv6]);
        }
    }

    [Fact]
    public void Ledger_survives_a_crash_and_restore_undoes_everything()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "dns-ledger.json");
        var runner = new FakeRunner();
        var native = new Win11NativeDoh(runner);

        // Change: backup first, then registration.
        var ledger = new DnsLedger(path);
        ledger.Update(s =>
        {
            s.Mode = "native";
            s.Adapters.Add(new AdapterDnsBackup { InterfaceId = "{wifi}", Ipv4 = ["192.168.1.1"] });
            s.Adapters.Add(new AdapterDnsBackup { InterfaceId = "{eth}" });
        });
        var added = native.Register(DohProvider.Get("quad9"));
        ledger.Update(s => s.AddedDohServers.AddRange(added));

        // "Crash": a new process only has the file.
        var after = new DnsLedger(path);
        Assert.True(after.HasPendingChanges);
        var adapters = new FakeAdapters { Broken = "{eth}" };
        var failed = DnsRestore.Run(after, adapters, native);

        Assert.Equal(["{eth}"], failed);
        Assert.Equal(["{wifi}"], adapters.Restored);
        Assert.Equal(["1.1.1.1"], runner.Registered);
        Assert.True(after.HasPendingChanges); // the failed adapter is kept for the next try

        adapters.Broken = null;
        Assert.Empty(DnsRestore.Run(after, adapters, native));
        Assert.False(after.HasPendingChanges);
        Assert.False(File.Exists(path));
    }
}

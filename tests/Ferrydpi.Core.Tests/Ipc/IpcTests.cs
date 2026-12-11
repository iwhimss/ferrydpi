using System.Net;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Finder;
using Ferrydpi.Core.Ipc;
using Ferrydpi.Core.Probes;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Strategies;

namespace Ferrydpi.Core.Tests.Ipc;

internal sealed class FakeConnection : IConnection
{
    public List<string> Calls { get; } = new();

    public event EventHandler<CandidateReport>? CandidateTested;
    public event EventHandler<ConnectionStatus>? StatusChanged;
    public event EventHandler<FinderProgress>? FinderProgressChanged;
    public event EventHandler<FinderResult>? FinderCompleted;

    public string Host => "local";
    public ConnectionStatus Status { get; private set; } = ConnectionStatus.Stopped;
    public FinderResult? LastFinderResult { get; private set; }
    public bool IsSearching => false;
    public bool HasSavedStrategy => true;
    public EngineMode Mode { get; private set; }
    public string PrimaryProfileId => "discord";

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        Calls.Add("start");
        Status = new ConnectionStatus(ConnectionState.Connected, Engine: "byedpi", Proxy: new IPEndPoint(IPAddress.Loopback, 10801), StrategyIds: ["bd-auto-v1"]);
        StatusChanged?.Invoke(this, Status);
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        Calls.Add("stop");
        Status = ConnectionStatus.Stopped;
        StatusChanged?.Invoke(this, Status);
        return Task.CompletedTask;
    }

    public Task<FinderResult?> SearchAsync(bool fullScan, CancellationToken cancellationToken = default)
    {
        Calls.Add("search:" + fullScan);
        FinderProgressChanged?.Invoke(this, new FinderProgress(FinderPhase.Tcp, 1, 2, "x", TimeSpan.FromSeconds(1), null));
        CandidateTested?.Invoke(this, new CandidateReport("x", 1, [new ProbeResult(ProbeKind.Tls, ProbeOutcome.Passed, TimeSpan.Zero, "ok")], "byedpi"));
        LastFinderResult = IpcTests.SampleResult();
        FinderCompleted?.Invoke(this, LastFinderResult);
        return Task.FromResult<FinderResult?>(LastFinderResult);
    }

    public Task StartVoiceOnlyAsync() { Calls.Add("voiceonly"); return Task.CompletedTask; }

    public Task<FinderResult?> SearchProfileAsync(string profileId, bool fullScan)
    {
        Calls.Add($"SearchProfile:{profileId}");
        return Task.FromResult<FinderResult?>(null);
    }

    public Task SearchAllAsync(bool fullScan)
    {
        Calls.Add("SearchAll");
        return Task.CompletedTask;
    }

    public Task ApplyProfilesAsync()
    {
        Calls.Add("ApplyProfiles");
        return Task.CompletedTask;
    }

    public Ferrydpi.Core.Dns.DnsStatus Dns { get; set; } = Ferrydpi.Core.Dns.DnsStatus.Off;

    public Task<string?> SaveTrialAsync(string? name) => Task.FromResult<string?>("user-1");

    public Task<bool> RemoveUserStrategyAsync(string id) => Task.FromResult(true);

    public Task<int> ImportUserStrategiesAsync(string json) => Task.FromResult(json.Length > 0 ? 1 : 0);

    public Task<bool> TryStrategyAsync(Strategies.StrategyProtocol protocol, IReadOnlyList<string> args, CancellationToken cancellationToken = default)
    {
        Calls.Add($"try:{protocol}:{string.Join(' ', args)}");
        return Task.FromResult(true);
    }

    public Task SetDnsProtectionAsync(bool enabled, string providerId)
    {
        Calls.Add($"dns:{enabled}:{providerId}");
        return Task.CompletedTask;
    }
    public void CancelSearch() => Calls.Add("cancel");
    public Task ConfirmVoiceAsync(bool works) { Calls.Add("voice:" + works); return Task.CompletedTask; }
    public void ForgetSaved() => Calls.Add("forget");
    public void SetMode(EngineMode mode) { Calls.Add("mode:" + mode); Mode = mode; }
}

public class IpcTests
{
    internal static FinderResult SampleResult()
    {
        var tcp = new StrategyCatalog().For("byedpi", StrategyProtocol.TcpTls)[0];
        var probes = new List<ProbeResult> { new(ProbeKind.Gateway, ProbeOutcome.Passed, TimeSpan.FromMilliseconds(120), "ok", "gateway.discord.gg") };
        return new FinderResult(FinderOutcome.Found, new StrategySet(tcp, null, null), probes, probes,
            [new CandidateReport(tcp.Id, tcp.Cost, probes, "byedpi")], TimeSpan.FromSeconds(9),
            new EngineError(EngineErrorKind.DriverLoadFailed, "x"), "byedpi");
    }

    private static string Pipe() => "Ferrydpi.Test." + Guid.NewGuid().ToString("N");

    [Fact]
    public void Messages_round_trip_with_finder_result_and_proxy()
    {
        var status = new ConnectionStatus(ConnectionState.Connected, Engine: "byedpi", Proxy: new IPEndPoint(IPAddress.Loopback, 1080));
        var message = new IpcMessage
        {
            Type = IpcMessageType.Event, Event = IpcEventKind.FinderCompleted, Result = SampleResult(),
            Snapshot = new IpcSnapshot(status, false, true, EngineMode.SafeOnly, "discord", SampleResult()),
        };

        var back = IpcMessage.Parse(message.ToLine())!;

        Assert.Equal("127.0.0.1:1080", back.Snapshot!.Status.Proxy!.ToString());
        Assert.True(back.Snapshot.Status.IsSafeMode);
        Assert.Equal(EngineMode.SafeOnly, back.Snapshot.Mode);
        Assert.True(back.Result!.FellBack);
        Assert.Equal("gateway.discord.gg", back.Result.Probes[0].Target);
        Assert.DoesNotContain('\n', message.ToLine());
    }

    [Fact]
    public void Wrong_version_or_garbage_is_ignored()
    {
        Assert.Null(IpcMessage.Parse("""{"v":99,"type":"request","command":"stop"}"""));
        Assert.Null(IpcMessage.Parse("not json"));
        Assert.Null(IpcMessage.Parse(new string('x', IpcMessage.MaxLineLength + 1)));
    }

    [Fact]
    public async Task Client_drives_the_service_connection_and_receives_events()
    {
        var pipe = Pipe();
        var service = new FakeConnection();
        await using var server = new IpcServer(service, _ => true, pipe);
        server.Start();
        await using var client = await RemoteConnection.TryConnectAsync(_ => true, TimeSpan.FromSeconds(5), pipe);
        Assert.NotNull(client);
        Assert.True(client!.HasSavedStrategy);

        var statuses = new List<ConnectionStatus>();
        var candidates = 0;
        client.StatusChanged += (_, s) => statuses.Add(s);
        client.CandidateTested += (_, _) => candidates++;

        await client.StartAsync();
        Assert.Equal(ConnectionState.Connected, client.Status.State);
        Assert.Equal(10801, client.Status.Proxy!.Port);

        var result = await client.SearchAsync(fullScan: true);
        Assert.Equal(FinderOutcome.Found, result!.Outcome);
        await client.ConfirmVoiceAsync(false);
        client.SetMode(EngineMode.SafeFirst);
        await client.StopAsync();

        Assert.Equal(["start", "search:True", "voice:False", "mode:SafeFirst", "stop"], service.Calls);
        Assert.Contains(statuses, s => s.State == ConnectionState.Connected);
        Assert.Equal(1, candidates);
        Assert.Equal(EngineMode.SafeFirst, client.Mode);
    }

    [Fact]
    public async Task Untrusted_client_is_dropped()
    {
        var pipe = Pipe();
        var service = new FakeConnection();
        await using var server = new IpcServer(service, _ => false, pipe);
        server.Start();

        var client = await RemoteConnection.TryConnectAsync(_ => true, TimeSpan.FromSeconds(3), pipe);

        Assert.Null(client);
        Assert.Empty(service.Calls);
    }

    [Fact]
    public async Task Pipe_from_an_unknown_server_is_not_used()
    {
        var pipe = Pipe();
        await using var server = new IpcServer(new FakeConnection(), _ => true, pipe);
        server.Start();

        var client = await RemoteConnection.TryConnectAsync(_ => false, TimeSpan.FromSeconds(3), pipe);

        Assert.Null(client);
    }

    [Fact]
    public async Task No_service_means_no_connection()
    {
        Assert.Null(await RemoteConnection.TryConnectAsync(_ => true, TimeSpan.FromMilliseconds(300), Pipe()));
    }

    [Fact]
    public void Only_our_binary_in_the_install_folder_is_trusted()
    {
        Assert.True(PipeIdentity.IsOurBinary(@"C:\Program Files\Ferrydpi\Ferrydpi.exe", @"C:\Program Files\Ferrydpi", "Ferrydpi.exe"));
        Assert.False(PipeIdentity.IsOurBinary(@"C:\Users\x\Downloads\Ferrydpi.exe", @"C:\Program Files\Ferrydpi", "Ferrydpi.exe"));
        Assert.False(PipeIdentity.IsOurBinary(@"C:\Program Files\Ferrydpi\other.exe", @"C:\Program Files\Ferrydpi", "Ferrydpi.exe"));
        Assert.False(PipeIdentity.IsOurBinary(null, @"C:\Program Files\Ferrydpi", "Ferrydpi.exe"));
    }
}

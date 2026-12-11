using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ferrydpi.Core.Common;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Finder;
using Ferrydpi.Core.Settings;

namespace Ferrydpi.Core.Ipc;

/// <summary>The only things the service accepts. Nothing carries a path, argument list or command line.</summary>
public enum IpcCommand
{
    GetStatus,
    Start,
    Stop,
    Search,
    CancelSearch,
    StartVoiceOnly,
    ConfirmVoice,
    ForgetSaved,
    SetMode,
    SearchProfile,
    SearchAll,
    ApplyProfiles,
    SetDns,
    TryStrategy,
    SaveTrial,
    RemoveUserStrategy,
    ImportStrategies,
}

public enum IpcMessageType { Request, Response, Event }

public enum IpcEventKind { Status, Progress, Candidate, FinderCompleted }

/// <summary>Everything the UI caches about the service's connection.</summary>
public sealed record IpcSnapshot(
    ConnectionStatus Status,
    bool IsSearching,
    bool HasSavedStrategy,
    EngineMode Mode,
    string PrimaryProfileId,
    FinderResult? LastFinderResult,
    Dns.DnsStatus? Dns = null);

/// <summary>One JSON line on the pipe. Fields not used by a message type stay null.</summary>
public sealed class IpcMessage
{
    public const int CurrentVersion = 1;

    /// <summary>Lines longer than this are rejected (a finder result is a few KB).</summary>
    public const int MaxLineLength = 1024 * 1024;

    public int V { get; set; } = CurrentVersion;

    public IpcMessageType Type { get; set; }

    public int Id { get; set; }

    // Request
    public IpcCommand? Command { get; set; }

    public bool? FullScan { get; set; }

    public bool? Works { get; set; }

    public EngineMode? Mode { get; set; }

    /// <summary>SearchProfile only; must be a valid profile id (checked by the service).</summary>
    public string? ProfileId { get; set; }

    /// <summary>SetDns only.</summary>
    public bool? Enabled { get; set; }

    /// <summary>SetDns only; a known provider id (checked by the service).</summary>
    public string? ProviderId { get; set; }

    /// <summary>TryStrategy only; validated against the engine allow-list by the service.</summary>
    public Strategies.StrategyProtocol? Protocol { get; set; }

    /// <summary>TryStrategy only.</summary>
    public List<string>? Args { get; set; }

    /// <summary>SaveTrial: display name; RemoveUserStrategy: id; ImportStrategies: the document (checked by the service).</summary>
    public string? Text { get; set; }

    /// <summary>Response to SaveTrial (id) and ImportStrategies (count).</summary>
    public string? Value { get; set; }

    // Response
    public bool Ok { get; set; }

    public string? Error { get; set; }

    public FinderResult? Result { get; set; }

    // Response to GetStatus, and every event
    public IpcSnapshot? Snapshot { get; set; }

    // Event
    public IpcEventKind? Event { get; set; }

    public FinderProgress? Progress { get; set; }

    public CandidateReport? Candidate { get; set; }

    public static readonly JsonSerializerOptions JsonOptions = CreateOptions();

    public string ToLine() => JsonSerializer.Serialize(this, JsonOptions);

    public static IpcMessage? Parse(string? line)
    {
        if (string.IsNullOrWhiteSpace(line) || line.Length > MaxLineLength) return null;
        try
        {
            var m = JsonSerializer.Deserialize<IpcMessage>(line, JsonOptions);
            return m is { V: CurrentVersion } ? m : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var o = new JsonSerializerOptions(AtomicFile.JsonOptions) { WriteIndented = false };
        o.Converters.Add(new IpEndPointConverter());
        return o;
    }

    private sealed class IpEndPointConverter : JsonConverter<IPEndPoint>
    {
        public override IPEndPoint? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            IPEndPoint.TryParse(reader.GetString() ?? string.Empty, out var ep) ? ep : null;

        public override void Write(Utf8JsonWriter writer, IPEndPoint value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
    }
}

using System.Net;
using System.Net.Sockets;
using Ferrydpi.Core.Engines.Zapret;
using Microsoft.Extensions.Logging;

namespace Ferrydpi.Core.Engines.ByeDpi;

/// <summary>
/// ByeDPI (ciadpi) as a local SOCKS5 proxy on 127.0.0.1. No driver and no administrator rights;
/// only programs started through the proxy (Discord via <c>DiscordLauncher</c>) are affected.
/// </summary>
public sealed class ByeDpiEngine : ProcessEngine
{
    public const string EngineId = "byedpi";
    public const int PreferredPort = 1080;
    private const string Executable = "byedpi/ciadpi.exe";

    private readonly EngineIntegrity _integrity;
    private readonly Func<int, bool> _portFree;

    public ByeDpiEngine(
        EngineIntegrity integrity,
        IEngineProcessFactory factory,
        ILogger<ByeDpiEngine> logger,
        EngineOptions? options = null,
        Func<int, bool>? portFree = null)
        : base(factory, logger, options)
    {
        _integrity = integrity;
        _portFree = portFree ?? IsPortFree;
    }

    public override string Id => EngineId;

    /// <summary>The proxy address while the engine runs (or the last one used).</summary>
    public IPEndPoint? Endpoint { get; private set; }

    public IPEndPoint? ProxyEndpoint => State == EngineState.Running ? Endpoint : null;

    protected override Task<EngineLaunch> PrepareAsync(EngineRequest request, CancellationToken cancellationToken)
    {
        var integrity = _integrity.Verify(EngineId);
        if (!integrity.IsOk)
        {
            var detail = string.Join(", ", integrity.Issues.Select(i => $"{i.RelativePath}: {i.Problem}"));
            throw new EnginePreparationException(new EngineError(EngineErrorKind.IntegrityFailed, detail));
        }

        var endpoint = new IPEndPoint(IPAddress.Loopback, ChoosePort(Endpoint?.Port));
        IReadOnlyList<string> args;
        try
        {
            args = ByeDpiArgumentBuilder.Build(request, endpoint);
        }
        catch (StrategyValidationException ex)
        {
            throw new EnginePreparationException(new EngineError(EngineErrorKind.InvalidArguments, ex.Message));
        }

        Endpoint = endpoint;
        var exe = _integrity.PathOf(Executable);
        return Task.FromResult(new EngineLaunch(exe, args, Path.GetDirectoryName(exe)!));
    }

    /// <summary>Keeps the previous port when possible so a running Discord keeps working after a restart.</summary>
    internal int ChoosePort(int? previous)
    {
        if (previous is { } p && _portFree(p)) return p;
        if (_portFree(PreferredPort)) return PreferredPort;
        for (var port = 10800; port < 10900; port++)
        {
            if (_portFree(port)) return port;
        }

        throw new EnginePreparationException(new EngineError(EngineErrorKind.PortUnavailable, "No free local port for the proxy"));
    }

    private static bool IsPortFree(int port)
    {
        try
        {
            using var probe = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { ExclusiveAddressUse = true };
            probe.Bind(new IPEndPoint(IPAddress.Loopback, port));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}

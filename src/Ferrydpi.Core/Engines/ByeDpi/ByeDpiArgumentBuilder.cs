using System.Net;
using System.Text.RegularExpressions;
using Ferrydpi.Core.Engines.Zapret;
using Ferrydpi.Core.Strategies;

namespace Ferrydpi.Core.Engines.ByeDpi;

/// <summary>
/// Builds the ciadpi argument list. Listening address and port always come from here (loopback only);
/// strategies contribute desync options as option/value pairs from an allow list.
/// </summary>
public static partial class ByeDpiArgumentBuilder
{
    /// <summary>Desync options a strategy may use. Everything else (listen address, files, logging) is reserved.</summary>
    private static readonly HashSet<string> Allowed = new(StringComparer.Ordinal)
    {
        "--split", "--disorder", "--oob", "--disoob", "--fake", "--fake-sni", "--ttl", "--fake-offset",
        "--fake-tls-mod", "--oob-data", "--mod-http", "--tlsrec", "--tlsminor", "--def-ttl", "--proto",
        "--round", "--auto", "--auto-mode", "--timeout", "--cache-ttl", "--pf",
    };

    public static IReadOnlyList<string> Build(EngineRequest request, IPEndPoint listen)
    {
        if (!IPAddress.IsLoopback(listen.Address)) throw new ArgumentException("ByeDPI must listen on loopback only", nameof(listen));

        var strategy = request.Profiles.Select(p => p.Strategies.Tcp).FirstOrDefault(s => s is not null)
            ?? throw new StrategyValidationException("ByeDPI needs a TCP strategy");
        if (request.Profiles.Select(p => p.Strategies.Tcp?.Id).Where(id => id is not null).Distinct().Count() > 1)
        {
            // One proxy serves every profile, so they must agree on the strategy.
            throw new StrategyValidationException("ByeDPI runs one strategy for all profiles");
        }

        return ["--ip", listen.Address.ToString(), "--port", listen.Port.ToString(System.Globalization.CultureInfo.InvariantCulture), .. Validated(strategy)];
    }

    public static IReadOnlyList<string> Validated(Strategy strategy)
    {
        if (strategy.Engine != ByeDpiEngine.EngineId) throw new StrategyValidationException($"{strategy.Id} is not a ByeDPI strategy");
        if (strategy.Protocol != StrategyProtocol.TcpTls) throw new StrategyValidationException($"{strategy.Id}: ByeDPI handles TCP only");
        if (strategy.Args.Count == 0 || strategy.Args.Count % 2 != 0) throw new StrategyValidationException($"{strategy.Id}: arguments must be option/value pairs");

        for (var i = 0; i < strategy.Args.Count; i += 2)
        {
            var option = strategy.Args[i];
            var value = strategy.Args[i + 1];
            if (!Allowed.Contains(option)) throw new StrategyValidationException($"{strategy.Id}: option '{option}' is not allowed");
            if (!SafeValue().IsMatch(value)) throw new StrategyValidationException($"{strategy.Id}: unsafe value for {option}");
        }

        return strategy.Args;
    }

    /// <summary>Positions like "1+s", "-1", "3:2:0+sm"; lists like "torst,redirect"; SNI templates like "*.com".</summary>
    [GeneratedRegex(@"^-?[A-Za-z0-9][A-Za-z0-9+:,.=*#?_-]{0,63}$|^-?[0-9]+$")]
    private static partial Regex SafeValue();
}

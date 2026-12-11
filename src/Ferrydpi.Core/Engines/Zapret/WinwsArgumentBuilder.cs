using System.Text.RegularExpressions;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Strategies;

namespace Ferrydpi.Core.Engines.Zapret;

/// <summary>Files the builder references for one profile (written by <see cref="HostlistWriter"/>).</summary>
public sealed record ProfileFiles(string? Hostlist, string? Ipset);

/// <summary>
/// Turns profiles + strategies into a winws argument list. Every argument is a separate array
/// element passed through ProcessStartInfo.ArgumentList; nothing is ever concatenated into a command line.
/// Strategies contribute only desync options; filters and file paths always come from here.
/// </summary>
public static partial class WinwsArgumentBuilder
{
    private static readonly string[] ReservedPrefixes = ["--wf-", "--filter-", "--hostlist", "--ipset", "--new", "--debug", "--daemon", "--pidfile", "--user", "--uid"];

    public static IReadOnlyList<string> Build(EngineRequest request, Func<Profile, ProfileFiles> files)
    {
        var tcpPorts = new SortedSet<string>(StringComparer.Ordinal);
        var udpPorts = new SortedSet<string>(StringComparer.Ordinal);
        var sections = new List<List<string>>();

        foreach (var run in request.Profiles)
        {
            var profile = run.Profile;
            var f = files(profile);
            var targets = Targets(f);

            if (run.Strategies.Tcp is { } tcp && targets.Count > 0)
            {
                var ports = PortList(profile.Traffic.TcpPorts);
                tcpPorts.UnionWith(ports.Split(','));
                sections.Add([$"--filter-tcp={ports}", .. targets, .. Validated(tcp, StrategyProtocol.TcpTls)]);
            }

            if (run.Strategies.Quic is { } quic && targets.Count > 0 && profile.Traffic.QuicPorts.Count > 0)
            {
                var ports = PortList(profile.Traffic.QuicPorts);
                udpPorts.UnionWith(ports.Split(','));
                sections.Add([$"--filter-udp={ports}", .. targets, .. Validated(quic, StrategyProtocol.UdpQuic)]);
            }

            if (run.Strategies.Voice is { } voice && profile.Traffic.Voice is { } v)
            {
                ValidatePortSpec(v.Ports);
                udpPorts.UnionWith(v.Ports.Split(','));
                var section = new List<string> { $"--filter-udp={v.Ports}" };
                if (v.L7.Count > 0)
                {
                    foreach (var l7 in v.L7)
                    {
                        if (!L7Name().IsMatch(l7)) throw new StrategyValidationException($"Invalid L7 protocol '{l7}'");
                    }

                    section.Add($"--filter-l7={string.Join(',', v.L7)}");
                }

                section.AddRange(Validated(voice, StrategyProtocol.UdpVoice));
                sections.Add(section);
            }
        }

        if (sections.Count == 0)
        {
            throw new StrategyValidationException("Nothing to run: no strategy matched any enabled profile.");
        }

        var args = new List<string>();
        if (tcpPorts.Count > 0) args.Add($"--wf-tcp={string.Join(',', tcpPorts)}");
        if (udpPorts.Count > 0) args.Add($"--wf-udp={string.Join(',', udpPorts)}");
        for (var i = 0; i < sections.Count; i++)
        {
            if (i > 0) args.Add("--new");
            args.AddRange(sections[i]);
        }

        return args;
    }

    /// <summary>Rejects strategy arguments that could change filtering, files or process behaviour.</summary>
    public static IReadOnlyList<string> Validated(Strategy strategy, StrategyProtocol expected)
    {
        if (strategy.Protocol != expected)
        {
            throw new StrategyValidationException($"{strategy.Id}: expected {expected}, got {strategy.Protocol}");
        }

        if (strategy.Args.Count == 0)
        {
            throw new StrategyValidationException($"{strategy.Id}: no arguments");
        }

        foreach (var arg in strategy.Args)
        {
            if (!SafeArg().IsMatch(arg))
            {
                throw new StrategyValidationException($"{strategy.Id}: argument '{arg}' has an invalid form");
            }

            if (ReservedPrefixes.Any(p => arg.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            {
                throw new StrategyValidationException($"{strategy.Id}: argument '{arg}' is reserved for Ferrydpi");
            }

            // File values (fake payloads, patterns) may only name a file in the engine folder: no drive paths.
            if (arg.IndexOf('=') is var eq and > 0 && DrivePath().IsMatch(arg[(eq + 1)..]))
            {
                throw new StrategyValidationException($"{strategy.Id}: argument '{arg}' points outside the Ferrydpi folder");
            }
        }

        return strategy.Args;
    }

    private static List<string> Targets(ProfileFiles f)
    {
        var list = new List<string>();
        if (f.Hostlist is not null) list.Add($"--hostlist={f.Hostlist}");
        if (f.Ipset is not null) list.Add($"--ipset={f.Ipset}");
        return list;
    }

    private static string PortList(IEnumerable<int> ports)
    {
        var valid = ports.Where(p => p is > 0 and < 65536).Distinct().OrderBy(p => p).ToList();
        if (valid.Count == 0) throw new StrategyValidationException("Profile has no valid ports");
        return string.Join(',', valid);
    }

    private static void ValidatePortSpec(string spec)
    {
        if (!PortSpec().IsMatch(spec)) throw new StrategyValidationException($"Invalid port spec '{spec}'");
    }

    // --name or --name=value; value limited to safe characters (no quotes, spaces or shell metacharacters).
    [GeneratedRegex(@"^--[a-z0-9][a-z0-9-]*(=[A-Za-z0-9_.,:+\-]+)?$")]
    private static partial Regex SafeArg();

    [GeneratedRegex(@"^\d{1,5}(-\d{1,5})?(,\d{1,5}(-\d{1,5})?)*$")]
    private static partial Regex PortSpec();

    [GeneratedRegex(@"^[A-Za-z]:")]
    private static partial Regex DrivePath();

    [GeneratedRegex(@"^[a-z0-9_]+$")]
    private static partial Regex L7Name();
}

public sealed class StrategyValidationException(string message) : Exception(message);

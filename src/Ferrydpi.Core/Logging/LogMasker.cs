using System.Net;
using System.Text.RegularExpressions;

namespace Ferrydpi.Core.Logging;

/// <summary>
/// Removes personal data from text before it is written anywhere: public IP addresses,
/// the Windows user name, the machine name and user profile paths.
/// Loopback and private-range addresses are kept because they help debugging and identify nobody.
/// </summary>
public sealed partial class LogMasker
{
    public const string Mask = "***";

    private readonly Regex? _identityPattern;
    private readonly Regex? _profilePattern;

    public LogMasker(string? userName, string? machineName, string? userProfilePath)
    {
        var words = new[] { userName, machineName }
            .Where(w => !string.IsNullOrWhiteSpace(w) && w!.Length >= 3)
            .Select(w => Regex.Escape(w!))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (words.Length > 0)
        {
            _identityPattern = new Regex(
                $@"(?<![\p{{L}}\p{{N}}_]){"(" + string.Join("|", words) + ")"}(?![\p{{L}}\p{{N}}_])",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        }

        if (!string.IsNullOrWhiteSpace(userProfilePath))
        {
            var parent = Path.GetDirectoryName(userProfilePath.TrimEnd('\\'));
            if (!string.IsNullOrEmpty(parent))
            {
                _profilePattern = new Regex(
                    Regex.Escape(parent.TrimEnd('\\')) + @"[\\/][^\\/\s""']+",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
            }
        }
    }

    public static LogMasker ForCurrentUser { get; } = new(
        Environment.UserName,
        Environment.MachineName,
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    public string Apply(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        if (_profilePattern is not null)
        {
            text = _profilePattern.Replace(text, m =>
            {
                var sep = m.Value.LastIndexOfAny(['\\', '/']);
                return m.Value[..(sep + 1)] + Mask;
            });
        }

        text = Ipv4Pattern().Replace(text, m => IsSafeToKeep(m.Value) ? m.Value : Mask);
        text = Ipv6Pattern().Replace(text, m => IsSafeToKeep(m.Value) ? m.Value : Mask);

        if (_identityPattern is not null)
        {
            text = _identityPattern.Replace(text, Mask);
        }

        return text;
    }

    internal static bool IsSafeToKeep(string candidate)
    {
        if (!IPAddress.TryParse(candidate, out var ip))
        {
            return true; // not an address after all (e.g. a version number like 1.2.3.4.5)
        }

        if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
        {
            return true;
        }

        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
        {
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6UniqueLocal;
        }

        var b = ip.GetAddressBytes();
        return b[0] == 10
               || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
               || (b[0] == 192 && b[1] == 168)
               || (b[0] == 169 && b[1] == 254)
               || (b[0] == 100 && b[1] >= 64 && b[1] <= 127);
    }

    [GeneratedRegex(@"(?<![\d.])(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|1?\d?\d)(?![\d.])")]
    private static partial Regex Ipv4Pattern();

    [GeneratedRegex(@"(?<![0-9A-Fa-f:])(?:[0-9A-Fa-f]{1,4}:){2,7}[0-9A-Fa-f]{1,4}(?![0-9A-Fa-f:])|(?<![0-9A-Fa-f:])(?:[0-9A-Fa-f]{1,4}:){1,6}:(?:[0-9A-Fa-f]{1,4}(?::[0-9A-Fa-f]{1,4}){0,5})?(?![0-9A-Fa-f:])")]
    private static partial Regex Ipv6Pattern();
}

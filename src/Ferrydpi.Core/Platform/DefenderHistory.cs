using Ferrydpi.Core.Dns;

namespace Ferrydpi.Core.Platform;

/// <summary>
/// Reads Windows Defender's threat history (Get-MpThreatDetection, read-only) to tell the user that Defender
/// quarantined an engine file. Ferrydpi never changes Defender settings or adds exclusions.
/// </summary>
public sealed class DefenderHistory(ICommandRunner runner)
{
    private const string PowerShell = @"WindowsPowerShell\v1.0\powershell.exe";

    /// <summary>True when Defender's history names a file inside <paramref name="directory"/>.</summary>
    public bool QuarantinedIn(string directory)
    {
        try
        {
            var (code, output) = runner.Run(PowerShell,
                ["-NoProfile", "-NonInteractive", "-Command", "Get-MpThreatDetection | ForEach-Object { $_.Resources }"]);
            return code == 0 && Mentions(output, directory);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            return false;
        }
    }

    /// <summary>Resources look like "file:_C:\path\winws.exe"; compared case-insensitively on the folder.</summary>
    internal static bool Mentions(string output, string directory)
    {
        var dir = Path.GetFullPath(directory).TrimEnd('\\') + "\\";
        return output.Split('\n').Select(l => l.Trim()).Any(l =>
        {
            var i = l.IndexOf(":_", StringComparison.Ordinal);
            var path = i >= 0 ? l[(i + 2)..] : l;
            return path.StartsWith(dir, StringComparison.OrdinalIgnoreCase);
        });
    }
}

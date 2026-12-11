using System.ServiceProcess;
using System.Text.Json;
using System.Text.RegularExpressions;
using Ferrydpi.Core.Common;

namespace Ferrydpi.Core.GameCompat;

/// <summary>What happens while an anti-cheat runs.</summary>
public enum GameAction
{
    /// <summary>Stop zapret, remove the WinDivert driver and keep Discord messages through ByeDPI (no driver).</summary>
    SafeMode,

    /// <summary>Stop everything and remove the driver until the game closes.</summary>
    StopEngine,

    /// <summary>Only tell the user.</summary>
    WarnOnly,
}

public sealed class AntiCheat
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>Process names without ".exe", lower case.</summary>
    public List<string> Processes { get; set; } = new();

    /// <summary>A kernel driver service loaded at boot (Vanguard's vgk): its presence alone is worth a warning.</summary>
    public string? BootDriver { get; set; }
}

public static partial class AntiCheatCatalog
{
    public const string CustomId = "custom";

    private static readonly Lazy<IReadOnlyList<AntiCheat>> Embedded = new(() =>
    {
        using var s = typeof(AntiCheatCatalog).Assembly.GetManifestResourceStream("Ferrydpi.Core.anticheat.json")!;
        var list = JsonSerializer.Deserialize<List<AntiCheat>>(s, AtomicFile.JsonOptions) ?? [];
        foreach (var a in list) a.Processes = a.Processes.Select(p => p.ToLowerInvariant()).ToList();
        return list;
    });

    public static IReadOnlyList<AntiCheat> All => Embedded.Value;

    /// <summary>"game", "game.exe", "C:\Games\game.exe" → "game". Null for anything that is not a plain file name.</summary>
    public static string? NormalizeProcessName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var name = Path.GetFileName(raw.Trim());
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        name = name.ToLowerInvariant();
        return ProcessNamePattern().IsMatch(name) ? name : null;
    }

    /// <summary>Which anti-cheats (and custom games) are running, given the current process names.</summary>
    public static IReadOnlyList<AntiCheat> Running(IEnumerable<string> processNames, IReadOnlyCollection<string> custom)
    {
        var names = processNames.Select(n => n.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
        var result = All.Where(a => a.Processes.Any(names.Contains)).ToList();
        var customRunning = custom.Select(NormalizeProcessName).Where(n => n is not null && names.Contains(n)).ToList();
        if (customRunning.Count > 0) result.Add(new AntiCheat { Id = CustomId, Name = customRunning[0]!, Processes = customRunning! });
        return result;
    }

    /// <summary>Boot-time anti-cheat drivers installed on this machine (Vanguard).</summary>
    public static IReadOnlyList<AntiCheat> InstalledBootDrivers(Func<string, bool>? serviceExists = null)
    {
        serviceExists ??= ServiceExists;
        return All.Where(a => a.BootDriver is { } d && serviceExists(d)).ToList();
    }

    private static bool ServiceExists(string name)
    {
        try
        {
            return ServiceController.GetDevices().Any(s => string.Equals(s.ServiceName, name, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    [GeneratedRegex(@"^[a-z0-9][a-z0-9 ._()\-]{0,63}$")]
    private static partial Regex ProcessNamePattern();
}

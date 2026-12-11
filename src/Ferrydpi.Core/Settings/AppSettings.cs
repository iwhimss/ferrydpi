namespace Ferrydpi.Core.Settings;

public enum ThemePreference { System, Light, Dark }

public enum CloseBehavior { MinimizeToTray, Exit }

/// <summary>Which engines the finder and Start may use, in order.</summary>
public enum EngineMode
{
    /// <summary>zapret first (messages + voice), ByeDPI when zapret cannot run or nothing passes.</summary>
    Auto,

    /// <summary>ByeDPI first, zapret only if ByeDPI finds nothing.</summary>
    SafeFirst,

    /// <summary>Safe mode: never load the WinDivert driver.</summary>
    SafeOnly,
}

/// <summary>User settings persisted to settings.json. Contains no personal data.</summary>
public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>"tr", "en" or null for "follow Windows".</summary>
    public string? Language { get; set; }

    public ThemePreference Theme { get; set; } = ThemePreference.System;

    public CloseBehavior CloseBehavior { get; set; } = CloseBehavior.MinimizeToTray;

    public bool CloseToTrayNoticeShown { get; set; }

    public bool FirstRunCompleted { get; set; }

    public bool AllowAsnLookup { get; set; } = true;

    public bool AllowUpdateCheck { get; set; } = true;

    /// <summary>Also offer pre-releases. Every 0.x release is a pre-release, so this is forced on before 1.0.</summary>
    /// <summary>
    /// Beta channel. Off for new installs from v1.0; settings written by a v0.x beta keep it on (the user joined the beta).
    /// Before v1.0 every release is beta, so the checker ignores this.
    /// </summary>
    public bool IncludeBetaUpdates { get; set; }

    /// <summary>DNS protection (DoH). Off by default: it changes the DNS of the whole system.</summary>
    public bool DnsProtection { get; set; }

    public string DnsProvider { get; set; } = Dns.DohProvider.DefaultId;

    /// <summary>When the system DNS gives no answer during a search, ask DoH once to tell blocking from a missing name.</summary>
    public bool DnsCheckWithDoh { get; set; } = true;

    /// <summary>Minutes between health checks while connected: 5, 10 or 30; 0 = off.</summary>
    public int HealthCheckMinutes { get; set; } = 10;

    /// <summary>React when an anti-cheat starts (games such as Valorant, FACEIT matches).</summary>
    public bool GameCompatEnabled { get; set; } = true;

    /// <summary>Shows raw engine commands, parameter editing and test details in the finder.</summary>
    public bool AdvancedMode { get; set; }

    /// <summary>The finder also tries the user's own strategies (first), when advanced mode is on.</summary>
    public bool SearchUserStrategies { get; set; } = true;

    public GameCompat.GameAction GameAction { get; set; } = GameCompat.GameAction.SafeMode;

    /// <summary>Extra process names (without .exe) the user wants treated like an anti-cheat.</summary>
    public List<string> CustomGameProcesses { get; set; } = new();

    /// <summary>"Skip this version": not offered automatically again (a manual check still shows it).</summary>
    public string? SkippedUpdateVersion { get; set; }

    public bool AllowStrategyUpdates { get; set; } = true;

    public bool ShowNotifications { get; set; } = true;

    public EngineMode EngineMode { get; set; } = EngineMode.Auto;

    /// <summary>Profile id -> selected strategy for that profile.</summary>
    public Dictionary<string, SelectedStrategy> SelectedStrategies { get; set; } = new();

    public List<string> EnabledProfiles { get; set; } = new() { "discord" };

    public AppSettings Clone() =>
        System.Text.Json.JsonSerializer.Deserialize<AppSettings>(
            System.Text.Json.JsonSerializer.Serialize(this, Common.AtomicFile.JsonOptions),
            Common.AtomicFile.JsonOptions)!;
}

public sealed class SelectedStrategy
{
    public string Engine { get; set; } = "zapret";

    /// <summary>One strategy id per protocol group (e.g. tcp and udp parts combined).</summary>
    public List<string> StrategyIds { get; set; } = new();

    public DateTimeOffset SelectedAt { get; set; }

    public string? Asn { get; set; }
}

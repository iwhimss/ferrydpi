namespace Ferrydpi.Core.Settings;

public enum ThemePreference { System, Light, Dark }

public enum CloseBehavior { MinimizeToTray, Exit }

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

    public bool AllowStrategyUpdates { get; set; } = true;

    public bool ShowNotifications { get; set; } = true;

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

using System.Text.Json;
using Ferrydpi.Core.Common;
using Ferrydpi.Core.Paths;
using Microsoft.Extensions.Logging;

namespace Ferrydpi.Core.Settings;

/// <summary>Loads and saves <see cref="AppSettings"/> atomically. A corrupt file is set aside, never lost.</summary>
public sealed class SettingsStore
{
    private readonly string _path;
    private readonly ILogger<SettingsStore>? _logger;
    private readonly object _gate = new();
    private AppSettings _current;

    public SettingsStore(AppPaths paths, ILogger<SettingsStore>? logger = null)
        : this(paths.SettingsFile, logger)
    {
    }

    internal SettingsStore(string path, ILogger<SettingsStore>? logger = null)
    {
        _path = path;
        _logger = logger;
        _current = Load();
    }

    public event EventHandler<AppSettings>? Changed;

    public AppSettings Current
    {
        get
        {
            lock (_gate)
            {
                return _current.Clone();
            }
        }
    }

    public void Update(Action<AppSettings> mutate)
    {
        AppSettings snapshot;
        lock (_gate)
        {
            var copy = _current.Clone();
            mutate(copy);
            copy.SchemaVersion = AppSettings.CurrentSchemaVersion;
            AtomicFile.WriteJson(_path, copy);
            _current = copy;
            snapshot = copy.Clone();
        }

        Changed?.Invoke(this, snapshot);
    }

    private AppSettings Load()
    {
        if (!File.Exists(_path))
        {
            return new AppSettings();
        }

        try
        {
            var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), AtomicFile.JsonOptions)
                         ?? new AppSettings();
            return Migrate(loaded);
        }
        catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException)
        {
            var aside = $"{_path}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmss}";
            try
            {
                File.Move(_path, aside, overwrite: true);
            }
            catch (IOException)
            {
            }

            _logger?.LogWarning("Settings file was unreadable and was moved aside; defaults are used. {Error}", ex.Message);
            return AtomicFile.ReadJson<AppSettings>(_path + ".bak") is { } backup ? Migrate(backup) : new AppSettings();
        }
    }

    private static AppSettings Migrate(AppSettings settings)
    {
        // Schema version 1 is the first one; future migrations go here, oldest first.
        settings.SchemaVersion = AppSettings.CurrentSchemaVersion;
        settings.SelectedStrategies ??= new();
        settings.EnabledProfiles ??= new() { "discord" };
        return settings;
    }
}

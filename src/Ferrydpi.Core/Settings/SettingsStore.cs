using System.Text.Json;
using Ferrydpi.Core.Common;
using Ferrydpi.Core.Platform;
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
    private DateTime _lastWrite;
    private FileSystemWatcher? _watcher;

    /// <summary>Machine-wide name; both the app (administrator) and the service (SYSTEM) can open it.</summary>
    public const string LockName = @"Global\Ferrydpi.Settings";

    public SettingsStore(AppPaths paths, ILogger<SettingsStore>? logger = null)
        : this(paths.SettingsFile, logger)
    {
    }

    internal SettingsStore(string path, ILogger<SettingsStore>? logger = null)
    {
        _path = path;
        _logger = logger;
        _current = Load();
        _lastWrite = SafeWriteTime();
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

    /// <summary>
    /// Read-modify-write under a machine-wide lock: the app and the Windows service share this file,
    /// so the latest copy on disk is read first and nothing the other process wrote is lost.
    /// </summary>
    public void Update(Action<AppSettings> mutate)
    {
        AppSettings snapshot;
        using (CrossProcessLock.Acquire(LockName))
        {
            lock (_gate)
            {
                var copy = (File.Exists(_path) ? Load() : _current).Clone();
                mutate(copy);
                copy.SchemaVersion = AppSettings.CurrentSchemaVersion;
                AtomicFile.WriteJson(_path, copy);
                _current = copy;
                _lastWrite = SafeWriteTime();
                snapshot = copy.Clone();
            }
        }

        Changed?.Invoke(this, snapshot);
    }

    /// <summary>Watches the file so a change made by the other process (app or service) shows up here.</summary>
    public void StartWatching()
    {
        if (_watcher is not null) return;
        var dir = Path.GetDirectoryName(_path)!;
        Directory.CreateDirectory(dir);
        _watcher = new FileSystemWatcher(dir, Path.GetFileName(_path)) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName };
        _watcher.Changed += (_, _) => _ = ReloadSoonAsync();
        _watcher.Created += (_, _) => _ = ReloadSoonAsync();
        _watcher.Renamed += (_, _) => _ = ReloadSoonAsync();
        _watcher.EnableRaisingEvents = true;
    }

    /// <summary>Re-reads the file if someone else wrote it; raises <see cref="Changed"/> when the content differs.</summary>
    public bool ReloadIfChanged()
    {
        AppSettings snapshot;
        lock (_gate)
        {
            var stamp = SafeWriteTime();
            if (stamp == _lastWrite) return false;
            _lastWrite = stamp;
            var loaded = Load();
            if (JsonSerializer.Serialize(loaded, AtomicFile.JsonOptions) == JsonSerializer.Serialize(_current, AtomicFile.JsonOptions)) return false;
            _current = loaded;
            snapshot = loaded.Clone();
        }

        _logger?.LogDebug("Settings changed by another process; reloaded");
        Changed?.Invoke(this, snapshot);
        return true;
    }

    private async Task ReloadSoonAsync()
    {
        // Atomic writes rename a temp file; wait until the writer is done.
        await Task.Delay(150).ConfigureAwait(false);
        try
        {
            using (CrossProcessLock.Acquire(LockName)) ReloadIfChanged();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException)
        {
            _logger?.LogDebug(ex, "Settings reload skipped");
        }
    }

    private DateTime SafeWriteTime()
    {
        try
        {
            return File.Exists(_path) ? File.GetLastWriteTimeUtc(_path) : DateTime.MinValue;
        }
        catch (IOException)
        {
            return DateTime.MinValue;
        }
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

namespace Ferrydpi.Core.Paths;

/// <summary>
/// Resolves every directory Ferrydpi reads from or writes to.
/// Installed mode keeps data under %ProgramData%\Ferrydpi so a SYSTEM service can share it;
/// portable mode (a "portable.flag" file next to the executable) keeps it under &lt;exe&gt;\data.
/// </summary>
public sealed class AppPaths
{
    public const string PortableFlagName = "portable.flag";

    public AppPaths(string appDirectory, string? programDataOverride = null)
    {
        AppDirectory = appDirectory;
        IsPortable = File.Exists(System.IO.Path.Combine(appDirectory, PortableFlagName));
        DataDirectory = IsPortable
            ? System.IO.Path.Combine(appDirectory, "data")
            : System.IO.Path.Combine(
                programDataOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Ferrydpi");
    }

    public static AppPaths ForCurrentProcess() => new(AppContext.BaseDirectory.TrimEnd('\\', '/'));

    public string AppDirectory { get; }
    public bool IsPortable { get; }
    public string DataDirectory { get; }

    public string LogsDirectory => System.IO.Path.Combine(DataDirectory, "logs");
    public string StateDirectory => System.IO.Path.Combine(DataDirectory, "state");
    public string CacheDirectory => System.IO.Path.Combine(DataDirectory, "cache");
    public string HostlistDirectory => System.IO.Path.Combine(StateDirectory, "hostlists");
    public string SettingsFile => System.IO.Path.Combine(DataDirectory, "settings.json");
    public string EnginesDirectory => System.IO.Path.Combine(AppDirectory, "engines");

    public void EnsureCreated()
    {
        foreach (var dir in new[] { DataDirectory, LogsDirectory, StateDirectory, CacheDirectory, HostlistDirectory })
        {
            Directory.CreateDirectory(dir);
        }
    }

    public string State(string fileName) => System.IO.Path.Combine(StateDirectory, fileName);
    public string Cache(string fileName) => System.IO.Path.Combine(CacheDirectory, fileName);
}

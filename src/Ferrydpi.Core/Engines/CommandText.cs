namespace Ferrydpi.Core.Engines;

/// <summary>Formats an engine command line for display and copying, without personal paths.</summary>
public static class CommandText
{
    public static string Format(IReadOnlyList<string> commandLine)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var appDir = AppContext.BaseDirectory.TrimEnd('\\');
        return string.Join(' ', commandLine.Select(a =>
        {
            if (appDir.Length > 0) a = a.Replace(appDir, "%FERRYDPI%", StringComparison.OrdinalIgnoreCase);
            if (profile.Length > 0) a = a.Replace(profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
            return a.Contains(' ', StringComparison.Ordinal) ? "\"" + a + "\"" : a;
        }));
    }
}

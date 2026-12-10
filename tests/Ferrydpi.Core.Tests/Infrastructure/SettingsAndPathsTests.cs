using System.Globalization;
using Ferrydpi.Core.Localization;
using Ferrydpi.Core.Paths;
using Ferrydpi.Core.Settings;

namespace Ferrydpi.Core.Tests.Infrastructure;

public sealed class TempDir : IDisposable
{
    public TempDir() => Directory.CreateDirectory(Path);

    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ferrydpi-tests", Guid.NewGuid().ToString("N"));

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}

public class SettingsAndPathsTests
{
    [Fact]
    public void Settings_round_trip()
    {
        using var dir = new TempDir();
        var store = new SettingsStore(dir.File("settings.json"));
        store.Update(s =>
        {
            s.Language = "tr";
            s.AllowAsnLookup = false;
        });

        var reloaded = new SettingsStore(dir.File("settings.json")).Current;
        Assert.Equal("tr", reloaded.Language);
        Assert.False(reloaded.AllowAsnLookup);
    }

    [Fact]
    public void Corrupt_settings_are_set_aside_and_defaults_used()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("settings.json"), "{ not json");

        var store = new SettingsStore(dir.File("settings.json"));

        Assert.True(store.Current.AllowAsnLookup);
        Assert.Single(Directory.GetFiles(dir.Path, "settings.json.corrupt-*"));
    }

    [Fact]
    public void Current_returns_a_copy()
    {
        using var dir = new TempDir();
        var store = new SettingsStore(dir.File("settings.json"));
        store.Current.EnabledProfiles.Add("x");
        Assert.DoesNotContain("x", store.Current.EnabledProfiles);
    }

    [Fact]
    public void Portable_flag_moves_data_next_to_exe()
    {
        using var dir = new TempDir();
        Assert.False(new AppPaths(dir.Path, dir.File("pd")).IsPortable);

        File.WriteAllText(dir.File(AppPaths.PortableFlagName), "");
        var paths = new AppPaths(dir.Path, dir.File("pd"));

        Assert.True(paths.IsPortable);
        Assert.Equal(dir.File("data"), paths.DataDirectory);
    }

    [Theory]
    [InlineData(null, "tr-TR", "tr")]
    [InlineData(null, "de-DE", "en")]
    [InlineData("en", "tr-TR", "en")]
    [InlineData("xx", "tr-TR", "tr")]
    public void Culture_resolution(string? choice, string installed, string expected) =>
        Assert.Equal(expected, CultureSelector.Resolve(choice, new CultureInfo(installed)));
}

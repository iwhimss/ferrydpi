using Ferrydpi.Core.Settings;

namespace Ferrydpi.Core.Tests.Infrastructure;

public class SharedSettingsTests
{
    [Fact]
    public void Two_processes_writing_the_same_file_keep_both_changes()
    {
        using var dir = new TempDir();
        var app = new SettingsStore(dir.File("settings.json"));
        var service = new SettingsStore(dir.File("settings.json"));

        app.Update(s => s.EngineMode = EngineMode.SafeOnly);
        service.Update(s => s.SelectedStrategies["discord"] = new SelectedStrategy { Engine = "byedpi", StrategyIds = ["bd-auto-v1"] });

        var reread = new SettingsStore(dir.File("settings.json")).Current;
        Assert.Equal(EngineMode.SafeOnly, reread.EngineMode);
        Assert.Equal("byedpi", reread.SelectedStrategies["discord"].Engine);
    }

    [Fact]
    public void Reload_picks_up_the_other_process_change_and_raises_changed()
    {
        using var dir = new TempDir();
        var app = new SettingsStore(dir.File("settings.json"));
        var service = new SettingsStore(dir.File("settings.json"));
        var raised = 0;
        app.Changed += (_, _) => raised++;

        Thread.Sleep(20); // distinct write time
        service.Update(s => s.EngineMode = EngineMode.SafeFirst);

        Assert.True(app.ReloadIfChanged());
        Assert.Equal(EngineMode.SafeFirst, app.Current.EngineMode);
        Assert.Equal(1, raised);
        Assert.False(app.ReloadIfChanged());
    }
}

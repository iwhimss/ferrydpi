using Ferrydpi.Core.Control;
using Ferrydpi.Core.GameCompat;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Strategies;
using Ferrydpi.Core.Tests.Control;
using Ferrydpi.Core.Tests.Infrastructure;

namespace Ferrydpi.Core.Tests.GameCompat;

public class GameCompatTests
{
    private sealed class FakeTarget : IGameModeTarget
    {
        public readonly List<string> Calls = new();

        public Task EnterGameModeAsync(GameAction action, string name)
        {
            Calls.Add($"enter:{action}:{name}");
            return Task.CompletedTask;
        }

        public Task ExitGameModeAsync()
        {
            Calls.Add("exit");
            return Task.CompletedTask;
        }
    }

    [Fact]
    public void Catalog_matches_processes_custom_games_and_boot_drivers()
    {
        Assert.Equal(["FACEIT"], AntiCheatCatalog.Running(["explorer", "FACEITClient"], []).Select(a => a.Name));
        Assert.Equal(["Riot Vanguard", "BattlEye"], AntiCheatCatalog.Running(["VALORANT-Win64-Shipping", "BEService"], []).Select(a => a.Name));
        // Vanguard's tray app and service run all the time; only a Riot game means game mode.
        Assert.Empty(AntiCheatCatalog.Running(["vgtray", "vgc"], []));
        var custom = AntiCheatCatalog.Running(["mygame"], ["C:\\Games\\MyGame.exe"]);
        Assert.Equal(AntiCheatCatalog.CustomId, custom.Single().Id);
        Assert.Equal("mygame", AntiCheatCatalog.NormalizeProcessName("MyGame.EXE"));
        Assert.Null(AntiCheatCatalog.NormalizeProcessName("a;rm -rf"));
        Assert.Equal(["Riot Vanguard"], AntiCheatCatalog.InstalledBootDrivers(n => n == "vgk").Select(a => a.Name));
    }

    [Fact]
    public async Task Monitor_enters_once_and_leaves_10_seconds_after_the_last_anti_cheat_closes()
    {
        using var dir = new TempDir();
        var settings = new SettingsStore(dir.File("settings.json"));
        var running = new List<string> { "explorer" };
        var now = DateTimeOffset.UtcNow;
        var target = new FakeTarget();
        using var monitor = new GameCompatMonitor(target, settings, processNames: () => running, clock: () => now);

        await monitor.TickAsync();
        Assert.Empty(target.Calls);

        running.Add("faceit");
        await monitor.TickAsync();
        running.Add("easyanticheat"); // a second one does not switch again
        await monitor.TickAsync();
        Assert.Equal(["enter:SafeMode:FACEIT"], target.Calls);
        Assert.Equal("FACEIT", monitor.Active);

        running.RemoveAll(n => n != "explorer");
        now += TimeSpan.FromSeconds(5);
        await monitor.TickAsync();
        Assert.Single(target.Calls); // launcher may restart it: wait

        now += TimeSpan.FromSeconds(6);
        await monitor.TickAsync();
        Assert.Equal("exit", target.Calls[^1]);
        Assert.Null(monitor.Active);
    }

    [Fact]
    public async Task Monitor_does_nothing_when_turned_off_and_uses_the_chosen_action()
    {
        using var dir = new TempDir();
        var settings = new SettingsStore(dir.File("settings.json"));
        settings.Update(s => s.GameCompatEnabled = false);
        var target = new FakeTarget();
        using var monitor = new GameCompatMonitor(target, settings, processNames: () => ["valorant-win64-shipping"]);
        await monitor.TickAsync();
        Assert.Empty(target.Calls);

        settings.Update(s =>
        {
            s.GameCompatEnabled = true;
            s.GameAction = GameAction.StopEngine;
        });
        await monitor.TickAsync();
        Assert.Equal(["enter:StopEngine:Riot Vanguard"], target.Calls);
    }

    [Fact]
    public async Task Safe_game_mode_unloads_the_driver_keeps_messages_on_byedpi_and_restores_zapret()
    {
        using var dir = new TempDir();
        var tcp = new StrategyCatalog().For("zapret", StrategyProtocol.TcpTls)[0].Id;
        var json = """{"schemaVersion":1,"selectedStrategies":{"discord":{"engine":"zapret","strategyIds":["TCP"]}}}""".Replace("TCP", tcp);
        var removed = 0;
        using var rig = ConnectionControllerTests.Make(dir, _ => true, json, removeDriver: () =>
        {
            removed++;
            return true;
        });
        var c = rig.Controller;
        await c.StartAsync();
        Assert.Equal("zapret", c.Status.Engine);

        await c.EnterGameModeAsync(GameAction.SafeMode, "FACEIT");
        Assert.Equal(1, removed);
        Assert.Equal(ConnectionState.Connected, c.Status.State);
        Assert.Equal("byedpi", c.Status.Engine);
        Assert.Equal("FACEIT", c.Status.GameMode);
        Assert.Equal(Ferrydpi.Core.Engines.EngineState.Stopped, rig.Zapret.State);
        Assert.Equal(tcp, c.Saved(c.Primary)!.Tcp!.Id); // the user's strategy is not replaced

        await c.StartAsync();
        Assert.Equal("byedpi", c.Status.Engine);

        await c.ExitGameModeAsync();
        Assert.Equal("zapret", c.Status.Engine);
        Assert.Null(c.Status.GameMode);
    }

    [Fact]
    public async Task Stop_game_mode_stays_stopped_and_warn_only_changes_nothing()
    {
        using var dir = new TempDir();
        var tcp = new StrategyCatalog().For("zapret", StrategyProtocol.TcpTls)[0].Id;
        var json = """{"schemaVersion":1,"selectedStrategies":{"discord":{"engine":"zapret","strategyIds":["TCP"]}}}""".Replace("TCP", tcp);
        using var rig = ConnectionControllerTests.Make(dir, _ => true, json, removeDriver: () => true);
        var c = rig.Controller;
        await c.StartAsync();

        await c.EnterGameModeAsync(GameAction.WarnOnly, "BattlEye");
        Assert.Equal("zapret", c.Status.Engine);
        Assert.Equal("BattlEye", c.Status.GameMode);
        await c.ExitGameModeAsync();

        await c.EnterGameModeAsync(GameAction.StopEngine, "Riot Vanguard");
        Assert.Equal(ConnectionState.Stopped, c.Status.State);
        Assert.Null(await c.SearchAsync(fullScan: false)); // nothing runs until the game closes
        await c.StartAsync();
        Assert.Equal(ConnectionState.Stopped, c.Status.State);
        await c.ExitGameModeAsync();
        Assert.Equal(ConnectionState.Connected, c.Status.State);
        Assert.Equal("zapret", c.Status.Engine);
    }

    [Fact]
    public async Task Search_in_safe_game_mode_uses_byedpi_only_and_keeps_the_saved_strategy()
    {
        using var dir = new TempDir();
        var tcp = new StrategyCatalog().For("zapret", StrategyProtocol.TcpTls)[0].Id;
        var json = """{"schemaVersion":1,"selectedStrategies":{"discord":{"engine":"zapret","strategyIds":["TCP"]}}}""".Replace("TCP", tcp);
        using var rig = ConnectionControllerTests.Make(dir, s => s?.StartsWith("bd-") == true, json, removeDriver: () => true);
        var c = rig.Controller;
        await c.EnterGameModeAsync(GameAction.SafeMode, "Riot Vanguard");
        var zapretStarts = rig.Zapret.Started.Count;

        var result = await c.SearchAsync(fullScan: false);

        Assert.Equal(Ferrydpi.Core.Finder.FinderOutcome.Found, result!.Outcome);
        Assert.Equal("byedpi", result.Engine);
        Assert.Equal(zapretStarts, rig.Zapret.Started.Count); // the driver is never loaded
        Assert.Equal("byedpi", c.Status.Engine);
        Assert.Equal(tcp, c.Saved(c.Primary)!.Tcp!.Id);
    }
}

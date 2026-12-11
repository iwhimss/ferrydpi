using Ferrydpi.Core.Control;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Strategies;
using Ferrydpi.Core.Tests.Control;
using Ferrydpi.Core.Tests.Infrastructure;

namespace Ferrydpi.Core.Tests.Advanced;

public class AdvancedModeTests
{
    [Fact]
    public async Task Trial_runs_edited_arguments_without_saving_them()
    {
        using var dir = new TempDir();
        var tcp = new StrategyCatalog().For("zapret", StrategyProtocol.TcpTls)[0].Id;
        var json = """{"schemaVersion":1,"selectedStrategies":{"discord":{"engine":"zapret","strategyIds":["TCP"]}}}""".Replace("TCP", tcp);
        using var rig = ConnectionControllerTests.Make(dir, _ => true, json);
        var c = rig.Controller;

        Assert.True(await c.TryStrategyAsync(StrategyProtocol.TcpTls, ["--dpi-desync=fake", "--dpi-desync-ttl=3"]));
        Assert.Equal(ConnectionState.Connected, c.Status.State);
        Assert.Contains("try-tcptls", c.Status.StrategyIds!);
        Assert.Equal(tcp, c.Saved(c.Primary)!.Tcp!.Id);
    }

    [Fact]
    public async Task Trial_rejects_reserved_options()
    {
        using var dir = new TempDir();
        using var rig = ConnectionControllerTests.Make(dir, _ => true);
        Assert.False(await rig.Controller.TryStrategyAsync(StrategyProtocol.TcpTls, ["--wf-tcp=1-65535"]));
        Assert.False(await rig.Controller.TryStrategyAsync(StrategyProtocol.TcpTls, ["--hostlist=C:\\Windows\\x.txt"]));
        Assert.Equal(EngineState.Stopped, rig.Zapret.State);
    }

    [Fact]
    public void Command_text_hides_the_user_profile_and_quotes_spaces()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var text = CommandText.Format(["winws.exe", $"--hostlist={profile}\\a b.txt"]);
        Assert.DoesNotContain(profile, text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"--hostlist=%USERPROFILE%\\a b.txt\"", text);
    }
}

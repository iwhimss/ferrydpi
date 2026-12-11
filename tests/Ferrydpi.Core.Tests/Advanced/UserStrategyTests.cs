using Ferrydpi.Core.Strategies;
using Ferrydpi.Core.Tests.Control;
using Ferrydpi.Core.Tests.Infrastructure;

namespace Ferrydpi.Core.Tests.Advanced;

public class UserStrategyTests
{
    private static Strategy Tcp(params string[] args) => new() { Engine = "zapret", Protocol = StrategyProtocol.TcpTls, Args = args.ToList() };

    [Fact]
    public void Store_validates_assigns_ids_and_survives_restart()
    {
        using var dir = new TempDir();
        var path = dir.File("user-strategies.json");
        var store = new UserStrategyStore(path);

        var a = store.Add(Tcp("--dpi-desync=fake", "--dpi-desync-ttl=4"));
        Assert.Equal("user-1", a!.Id);
        Assert.Same(a, store.Add(Tcp("--dpi-desync=fake", "--dpi-desync-ttl=4"))); // no duplicates
        Assert.Null(store.Add(Tcp("--wf-tcp=1-65535")));                          // reserved
        Assert.Null(store.Add(Tcp("--dpi-desync-fake-tls=C:payload.bin")));       // outside the Ferrydpi folder
        Assert.Null(store.Add(new Strategy { Engine = "other", Protocol = StrategyProtocol.TcpTls, Args = ["--x"] }));

        var again = new UserStrategyStore(path);
        Assert.Equal(["user-1"], again.All.Select(s => s.Id));
        Assert.True(again.Remove("user-1"));
        Assert.Empty(new UserStrategyStore(path).All);
    }

    [Fact]
    public void Export_and_import_round_trip_with_operator_only()
    {
        using var dir = new TempDir();
        var store = new UserStrategyStore(dir.File("u.json"));
        var json = UserStrategyStore.Export(Tcp("--dpi-desync=split2"), "16135");
        Assert.Contains("\"testedOn\": \"AS16135\"", json);

        var added = store.Import(json);
        Assert.Single(added);
        Assert.StartsWith(UserStrategyStore.IdPrefix, added[0].Id);
        Assert.Throws<InvalidDataException>(() => store.Import("""{"schemaVersion":9,"strategies":[]}"""));
        Assert.Empty(store.Import("""{"schemaVersion":1,"strategies":[{"id":"x","engine":"zapret","protocol":"TcpTls","args":["--debug=1"]}]}"""));
    }

    [Fact]
    public void Catalog_resolves_user_strategies_and_searches_them_first_only_when_asked()
    {
        var catalog = new StrategyCatalog();
        var mine = Tcp("--dpi-desync=split2");
        mine.Id = "user-1";
        catalog.SetUserStrategies([mine]);
        Assert.Same(mine, catalog.Find("user-1"));
        Assert.DoesNotContain(mine, catalog.For("zapret", StrategyProtocol.TcpTls));
        catalog.SearchUserStrategies = true;
        Assert.Same(mine, catalog.For("zapret", StrategyProtocol.TcpTls)[0]);
    }

    [Fact]
    public async Task Passing_trial_is_saved_as_the_selected_strategy()
    {
        using var dir = new TempDir();
        var store = new UserStrategyStore(dir.File("u.json"));
        using var rig = ConnectionControllerTests.Make(dir, _ => true, userStrategies: store);
        var c = rig.Controller;
        Assert.Null(await c.SaveTrialAsync("x")); // nothing tried yet

        Assert.True(await c.TryStrategyAsync(StrategyProtocol.TcpTls, ["--dpi-desync=fake"]));
        var id = await c.SaveTrialAsync("Superonline");
        Assert.Equal("user-1", id);
        Assert.Equal("user-1", c.Saved(c.Primary)!.Tcp!.Id);
        Assert.Equal("Superonline", store.All[0].Name!.En);
        Assert.Equal(1, await c.ImportUserStrategiesAsync(UserStrategyStore.Export(Tcp("--dpi-desync=split2"))));
        Assert.True(await c.RemoveUserStrategyAsync("user-2"));
        Assert.False(await c.RemoveUserStrategyAsync("zapret-1"));
    }
}

public class SecureDirectoryTests
{
    [Fact]
    public void Restricted_folder_gives_users_read_only()
    {
        // Needs admin rights (afterwards only admins may delete the folder); skipped in a normal test run.
        if (!Ferrydpi.Core.Platform.Elevation.IsElevated) return;
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "data");
        Assert.False(Ferrydpi.Core.Platform.SecureDirectory.IsRestricted(path));
        Ferrydpi.Core.Platform.SecureDirectory.Restrict(path);
        Assert.True(Ferrydpi.Core.Platform.SecureDirectory.IsRestricted(path));
    }
}

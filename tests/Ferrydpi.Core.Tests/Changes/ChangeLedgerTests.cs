using Ferrydpi.Core.Changes;
using Ferrydpi.Core.Tests.Infrastructure;

namespace Ferrydpi.Core.Tests.Changes;

/// <summary>A change on a pretend system: a shared set of present keys plus a log of reverts.</summary>
internal sealed class FakeChange(string key, HashSet<string> system, List<string> log, bool failRevert = false, Func<Task>? apply = null) : IChange
{
    public string Kind => "fake";

    public string Key => key;

    public IReadOnlyDictionary<string, string> Data => new Dictionary<string, string> { ["key"] = key };

    public async Task ApplyAsync(CancellationToken cancellationToken = default)
    {
        if (apply is not null) await apply();
        system.Add(key);
    }

    public Task RevertAsync(CancellationToken cancellationToken = default)
    {
        if (failRevert) throw new InvalidOperationException("locked");
        system.Remove(key);
        log.Add(key);
        return Task.CompletedTask;
    }

    public bool Verify() => system.Contains(key);

    public ChangeText Describe() => new("Change_fake", key);
}

public class ChangeLedgerTests
{
    private readonly HashSet<string> _system = new();
    private readonly List<string> _log = new();
    private readonly HashSet<string> _failing = new();

    private ChangeLedger Make(TempDir dir) =>
        new(dir.File("ledger.json"), new ChangeKinds().Register("fake", d => new FakeChange(d["key"], _system, _log, _failing.Contains(d["key"]))));

    private FakeChange Change(string key, Func<Task>? apply = null) => new(key, _system, _log, _failing.Contains(key), apply);

    [Fact]
    public async Task Reverts_newest_first_and_survives_restart()
    {
        using var dir = new TempDir();
        var ledger = Make(dir);
        foreach (var k in new[] { "a", "b", "c" }) await ledger.ApplyAsync(Change(k));

        var reopened = Make(dir);
        Assert.Equal(3, reopened.Entries.Count);
        var result = await reopened.RevertAllAsync();

        Assert.True(result.AllReverted);
        Assert.Equal(["c", "b", "a"], _log);
        Assert.Empty(_system);
        Assert.Empty(Make(dir).Entries);
    }

    [Fact]
    public async Task A_failing_step_is_skipped_and_reported()
    {
        using var dir = new TempDir();
        var ledger = Make(dir);
        foreach (var k in new[] { "a", "b", "c" }) await ledger.ApplyAsync(Change(k));
        _failing.Add("b");

        var result = await Make(dir).RevertAllAsync();

        Assert.Equal(["c", "a"], _log);
        Assert.Single(result.Failed);
        Assert.Equal("b", result.Failed[0].Entry.Record.Key);
        Assert.Single(Make(dir).Entries); // b stays recorded so it can be retried
    }

    [Fact]
    public async Task Interrupted_change_is_undone_at_next_start()
    {
        using var dir = new TempDir();
        var gate = new TaskCompletionSource();
        var ledger = Make(dir);
        // The apply step "hangs": the intent is on disk but the process never reaches "applied".
        var pending = ledger.ApplyAsync(Change("half", async () => { _system.Add("half"); await gate.Task; }));

        var afterCrash = Make(dir);
        Assert.Equal(ChangeState.Intent, afterCrash.Entries.Single().Record.State);
        var recovered = await afterCrash.RecoverInterruptedAsync();

        Assert.Single(recovered);
        Assert.DoesNotContain("half", _system);
        Assert.Empty(Make(dir).Entries);
        gate.SetResult();
        await pending;
    }

    private static System.Diagnostics.Process Sleeper() =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c ping -n 30 127.0.0.1 >nul") { CreateNoWindow = true, UseShellExecute = false })!;

    private void WriteIntent(TempDir dir, string key, System.Diagnostics.Process owner)
    {
        _system.Add(key);
        var file = new LedgerFile();
        file.Entries.Add(new ChangeRecord
        {
            Kind = "fake", Key = key, Data = new() { ["key"] = key }, State = ChangeState.Intent, At = DateTimeOffset.UtcNow,
            OwnerPid = owner.Id, OwnerStartedAt = new DateTimeOffset(owner.StartTime.ToUniversalTime(), TimeSpan.Zero),
        });
        Ferrydpi.Core.Common.AtomicFile.WriteJson(dir.File("ledger.json"), file);
    }

    [Fact]
    public async Task Intent_of_another_running_process_is_not_undone()
    {
        // The app writes the service intent and starts the service; the starting service must not remove itself.
        using var dir = new TempDir();
        using var owner = Sleeper();
        try
        {
            WriteIntent(dir, "svc", owner);
            var recovered = await Make(dir).RecoverInterruptedAsync();

            Assert.Empty(recovered);
            Assert.Contains("svc", _system);
            Assert.Single(Make(dir).Entries);
        }
        finally
        {
            owner.Kill(entireProcessTree: true);
        }
    }

    [Fact]
    public async Task Intent_of_a_process_that_died_is_undone()
    {
        using var dir = new TempDir();
        using var owner = Sleeper();
        WriteIntent(dir, "svc", owner);
        owner.Kill(entireProcessTree: true);
        await owner.WaitForExitAsync();

        var recovered = await Make(dir).RecoverInterruptedAsync();

        Assert.Single(recovered);
        Assert.DoesNotContain("svc", _system);
    }

    [Fact]
    public async Task Two_instances_on_one_file_keep_each_others_entries()
    {
        // App and service each hold a ledger on the same file.
        using var dir = new TempDir();
        var app = Make(dir);
        var service = Make(dir);

        await app.ApplyAsync(Change("svc"));
        service.Observe(Change("drv"));
        await app.ApplyAsync(Change("task"));

        Assert.Equal(["svc", "drv", "task"], Make(dir).Entries.Select(e => e.Record.Key));
        Assert.All(Make(dir).Entries, e => Assert.Equal(ChangeState.Applied, e.Record.State));
    }

    [Fact]
    public async Task Failed_apply_is_rolled_back_and_not_recorded()
    {
        using var dir = new TempDir();
        var ledger = Make(dir);

        await Assert.ThrowsAsync<IOException>(() => ledger.ApplyAsync(Change("x", () => { _system.Add("x"); throw new IOException("disk"); })));

        Assert.DoesNotContain("x", _system);
        Assert.Empty(ledger.Entries);
    }

    [Fact]
    public async Task Damaged_file_falls_back_to_backup()
    {
        using var dir = new TempDir();
        var ledger = Make(dir);
        await ledger.ApplyAsync(Change("a"));
        await ledger.ApplyAsync(Change("b")); // backup now holds the state after "a"
        File.WriteAllText(dir.File("ledger.json"), "{ not json");

        var reopened = Make(dir);

        Assert.Contains(reopened.Entries, e => e.Record.Key == "a");
    }

    [Fact]
    public void Observe_keeps_one_entry_and_prune_drops_vanished_changes()
    {
        using var dir = new TempDir();
        var ledger = Make(dir);
        _system.Add("drv");
        ledger.Observe(Change("drv"));
        ledger.Observe(Change("drv"));
        Assert.Single(ledger.Entries);

        _system.Remove("drv");
        Assert.Equal(1, ledger.Prune());
        Assert.Empty(ledger.Entries);
    }
}

public class ScheduledTaskXmlTests
{
    [Fact]
    public void Task_xml_is_valid_and_escapes_the_path()
    {
        var xml = new ScheduledTaskChange(@"C:\Apps\A&B\Ferrydpi.exe", "S-1-5-21-1-2-3-1001").Xml();

        var doc = System.Xml.Linq.XDocument.Parse(xml);
        var ns = doc.Root!.Name.Namespace;
        Assert.Equal(@"C:\Apps\A&B\Ferrydpi.exe", doc.Descendants(ns + "Command").Single().Value);
        Assert.Equal("--tray", doc.Descendants(ns + "Arguments").Single().Value);
        Assert.Equal("HighestAvailable", doc.Descendants(ns + "RunLevel").Single().Value);
        Assert.All(doc.Descendants(ns + "UserId"), u => Assert.Equal("S-1-5-21-1-2-3-1001", u.Value));
    }
}

using Ferrydpi.Core.Health;
using Ferrydpi.Core.Tests.Infrastructure;

namespace Ferrydpi.Core.Tests.Health;

public class HealthTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

    [Fact]
    public void Three_failures_in_a_row_are_needed_and_retries_come_after_30_seconds()
    {
        var p = new HealthPolicy();
        Assert.Equal((HealthState.Healthy, Interval), p.OnResult(HealthOutcome.Pass, Interval));
        Assert.Equal((HealthState.Suspect, TimeSpan.FromSeconds(30)), p.OnResult(HealthOutcome.Fail, Interval));
        Assert.Equal((HealthState.Suspect, TimeSpan.FromSeconds(30)), p.OnResult(HealthOutcome.Fail, Interval));
        Assert.Equal((HealthState.Broken, Interval), p.OnResult(HealthOutcome.Fail, Interval));
        Assert.Equal(HealthState.Healthy, p.OnResult(HealthOutcome.Pass, Interval).State);
    }

    [Fact]
    public void A_pass_between_failures_resets_the_count()
    {
        var p = new HealthPolicy();
        p.OnResult(HealthOutcome.Fail, Interval);
        p.OnResult(HealthOutcome.Fail, Interval);
        p.OnResult(HealthOutcome.Pass, Interval);
        p.OnResult(HealthOutcome.Fail, Interval);
        p.OnResult(HealthOutcome.Fail, Interval);
        Assert.Equal(HealthState.Suspect, p.State);
    }

    [Fact]
    public void No_internet_never_blames_the_strategy()
    {
        var p = new HealthPolicy();
        p.OnResult(HealthOutcome.Fail, Interval);
        p.OnResult(HealthOutcome.Fail, Interval);
        for (var i = 0; i < 10; i++) Assert.Equal(HealthState.Offline, p.OnResult(HealthOutcome.NoInternet, Interval).State);
        Assert.Equal(TimeSpan.FromSeconds(60), p.OnResult(HealthOutcome.NoInternet, Interval).Next);
        // Failures before the outage do not count: two more are not enough.
        p.OnResult(HealthOutcome.Fail, Interval);
        Assert.Equal(HealthState.Suspect, p.OnResult(HealthOutcome.Fail, Interval).State);
    }

    [Fact]
    public async Task A_check_with_the_neutral_endpoint_down_is_no_internet()
    {
        using var monitor = new HealthMonitor(_ => Task.FromResult(false), _ => Task.FromResult(false), () => Interval);
        Assert.Equal(HealthOutcome.NoInternet, await monitor.CheckOnceAsync(default));

        using var broken = new HealthMonitor(_ => Task.FromResult(false), _ => Task.FromResult(true), () => Interval);
        if (System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()) Assert.Equal(HealthOutcome.Fail, await broken.CheckOnceAsync(default));

        using var throwing = new HealthMonitor(_ => throw new HttpRequestException("reset"), _ => throw new HttpRequestException("down"), () => Interval);
        Assert.Equal(HealthOutcome.NoInternet, await throwing.CheckOnceAsync(default));
    }

    [Fact]
    public async Task Trigger_soon_runs_a_check_without_waiting_for_the_interval()
    {
        var delays = new List<TimeSpan>();
        var checks = 0;
        var checkedOnce = new TaskCompletionSource();
        using var monitor = new HealthMonitor(
            _ =>
            {
                Interlocked.Increment(ref checks);
                return Task.FromResult(true);
            },
            _ => Task.FromResult(true),
            () => Interval,
            delay: (d, ct) =>
            {
                lock (delays) delays.Add(d);
                return d == HealthMonitor.TriggerDelay ? Task.CompletedTask : Task.Delay(Timeout.Infinite, ct);
            });
        var reports = new List<HealthState>();
        monitor.Changed += (_, r) =>
        {
            lock (reports) reports.Add(r.State);
            if (r.State == HealthState.Healthy) checkedOnce.TrySetResult();
        };

        monitor.Start();
        await Task.Delay(100);
        Assert.Equal(0, checks); // waiting for the 10 minutes

        monitor.TriggerSoon(); // e.g. woke up from sleep
        await checkedOnce.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(HealthState.Healthy, monitor.Report.State);
        lock (delays) Assert.Contains(HealthMonitor.TriggerDelay, delays);

        monitor.Stop();
        Assert.Equal(HealthState.Unknown, monitor.Report.State);
        Assert.False(monitor.IsRunning);
    }

    [Fact]
    public void Off_means_the_monitor_does_not_start()
    {
        using var monitor = new HealthMonitor(_ => Task.FromResult(true), _ => Task.FromResult(true), () => TimeSpan.Zero);
        monitor.Start();
        Assert.False(monitor.IsRunning);
    }

    [Fact]
    public void History_keeps_24_hours_on_disk_and_summarizes()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "health-history.json");
        var now = DateTimeOffset.Now;
        var history = new HealthHistory(path, () => now);
        history.Add(new HealthEntry(now - TimeSpan.FromHours(30), HealthOutcome.Pass, HealthState.Healthy));
        history.Add(new HealthEntry(now - TimeSpan.FromHours(1), HealthOutcome.Fail, HealthState.Broken));
        history.Add(new HealthEntry(now, HealthOutcome.Pass, HealthState.Healthy));

        var reloaded = new HealthHistory(path, () => now);
        Assert.Equal(2, reloaded.Entries.Count);
        var summary = reloaded.Summary().ToDictionary(k => k.Key, v => v.Value);
        Assert.Contains("Pass 1", summary["Health checks (24h)"]);
        Assert.Contains("Fail 1", summary["Health checks (24h)"]);
        Assert.True(summary.ContainsKey("Health last broken"));
    }
}

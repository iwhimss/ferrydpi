namespace Ferrydpi.Core.Health;

public enum HealthState
{
    Unknown,
    Healthy,

    /// <summary>One or two failed checks; retrying in 30 s before blaming the strategy.</summary>
    Suspect,

    /// <summary>The internet itself is down: the strategy is not blamed.</summary>
    Offline,

    /// <summary>Three failures in a row with the internet up: the strategy stopped working.</summary>
    Broken,
}

public enum HealthOutcome { Pass, Fail, NoInternet }

public sealed record HealthReport(HealthState State, DateTimeOffset? LastCheck = null, int Failures = 0)
{
    public static readonly HealthReport Unknown = new(HealthState.Unknown);
}

/// <summary>Turns single check results into a state without false alarms. Pure: no clock, no I/O.</summary>
public sealed class HealthPolicy
{
    public const int FailuresForBroken = 3;
    public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan OfflineDelay = TimeSpan.FromSeconds(60);

    public HealthState State { get; private set; } = HealthState.Unknown;

    public int Failures { get; private set; }

    /// <summary>New state and how long to wait before the next check.</summary>
    public (HealthState State, TimeSpan Next) OnResult(HealthOutcome outcome, TimeSpan interval)
    {
        switch (outcome)
        {
            case HealthOutcome.Pass:
                Failures = 0;
                State = HealthState.Healthy;
                return (State, interval);
            case HealthOutcome.NoInternet:
                // Failures before the outage do not carry over: the next failures must prove themselves again.
                Failures = 0;
                if (State != HealthState.Broken) State = HealthState.Offline;
                return (State, Min(OfflineDelay, interval));
            default:
                Failures++;
                if (Failures >= FailuresForBroken)
                {
                    State = HealthState.Broken;
                    return (State, interval);
                }

                if (State != HealthState.Broken) State = HealthState.Suspect;
                return (State, Min(RetryDelay, interval));
        }
    }

    public void Reset()
    {
        State = HealthState.Unknown;
        Failures = 0;
    }

    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;
}

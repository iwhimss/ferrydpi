namespace Ferrydpi.Core.Changes;

/// <summary>
/// One change Ferrydpi makes to the system (service, driver, scheduled task, shortcut, proxy, DNS).
/// The ledger records it before it happens so it can always be undone.
/// </summary>
public interface IChange
{
    /// <summary>Stable type name stored in the ledger, e.g. "windivert-driver".</summary>
    string Kind { get; }

    /// <summary>Identity within the kind; recording the same key twice keeps one entry.</summary>
    string Key { get; }

    /// <summary>Everything needed to rebuild this change from the ledger (no personal data).</summary>
    IReadOnlyDictionary<string, string> Data { get; }

    /// <summary>Makes the change. Changes made by someone else (e.g. winws loading its driver) do nothing here.</summary>
    Task ApplyAsync(CancellationToken cancellationToken = default);

    /// <summary>Restores the previous state. Must be safe to call when the change is already gone.</summary>
    Task RevertAsync(CancellationToken cancellationToken = default);

    /// <summary>True while the change is still present on the system.</summary>
    bool Verify();

    /// <summary>Text for the user: a resource key ("Change_" + Kind by default) and its arguments.</summary>
    ChangeText Describe();
}

public sealed record ChangeText(string Key, params string[] Args);

public enum ChangeState
{
    /// <summary>Written before the change is applied; seen at startup means the process died mid-way.</summary>
    Intent,

    Applied,
}

public sealed class ChangeRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Kind { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public Dictionary<string, string> Data { get; set; } = new();

    public ChangeState State { get; set; }

    public DateTimeOffset At { get; set; }

    /// <summary>Process that wrote an intent; while it is still alive the change is in progress, not interrupted.</summary>
    public int? OwnerPid { get; set; }

    /// <summary>Start time of <see cref="OwnerPid"/>, so a reused process id is not mistaken for the owner.</summary>
    public DateTimeOffset? OwnerStartedAt { get; set; }
}

public sealed class LedgerFile
{
    public int SchemaVersion { get; set; } = 1;

    public List<ChangeRecord> Entries { get; set; } = new();
}

/// <summary>Rebuilds changes from ledger records; each change type registers its kind once at startup.</summary>
public sealed class ChangeKinds
{
    private readonly Dictionary<string, Func<IReadOnlyDictionary<string, string>, IChange>> _factories = new(StringComparer.Ordinal);

    public ChangeKinds Register(string kind, Func<IReadOnlyDictionary<string, string>, IChange> factory)
    {
        _factories[kind] = factory;
        return this;
    }

    public IChange? Create(ChangeRecord record) =>
        _factories.TryGetValue(record.Kind, out var f) ? f(record.Data) : null;
}

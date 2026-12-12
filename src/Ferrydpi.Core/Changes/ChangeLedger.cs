using Ferrydpi.Core.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ferrydpi.Core.Changes;

public sealed record LedgerEntry(ChangeRecord Record, IChange? Change)
{
    public bool IsKnown => Change is not null;
}

public sealed record RevertResult(IReadOnlyList<LedgerEntry> Reverted, IReadOnlyList<(LedgerEntry Entry, string Error)> Failed)
{
    public bool AllReverted => Failed.Count == 0;
}

/// <summary>
/// Record of every system change, written before the change is made ("intent") and marked "applied" after.
/// Uninstall and "Repair / clean" replay it backwards. Written atomically; the previous copy is kept as
/// <c>ledger.json.bak</c> and read when the main file is damaged.
/// The app and the service share the file, so every read and write starts from the copy on disk.
/// </summary>
public sealed class ChangeLedger
{
    private readonly string _path;
    private readonly ChangeKinds _kinds;
    private readonly ILogger _logger;
    private readonly object _lock = new();
    private LedgerFile _file;

    public ChangeLedger(string path, ChangeKinds kinds, ILogger<ChangeLedger>? logger = null)
    {
        _path = path;
        _kinds = kinds;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        _file = Load();
    }

    public event EventHandler? Changed;

    public string BackupPath => _path + ".bak";

    public IReadOnlyList<LedgerEntry> Entries
    {
        get
        {
            lock (_lock)
            {
                Refresh();
                return _file.Entries.Select(r => new LedgerEntry(r, _kinds.Create(r))).ToList();
            }
        }
    }

    /// <summary>Two-phase: intent is saved, the change is applied, then marked applied. A failed apply is reverted and dropped.</summary>
    public async Task ApplyAsync(IChange change, CancellationToken cancellationToken = default)
    {
        var record = Upsert(change, ChangeState.Intent);
        try
        {
            await change.ApplyAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Change {Kind} failed; rolling back", change.Kind);
            await TryRevert(change).ConfigureAwait(false);
            Remove(record.Id);
            throw;
        }

        SetState(record.Id, ChangeState.Applied);
        _logger.LogInformation("Change applied: {Kind} {Key}", change.Kind, change.Key);
    }

    /// <summary>Records a change something else already made (e.g. winws loading the WinDivert driver).</summary>
    public void Observe(IChange change)
    {
        lock (_lock)
        {
            if (_file.Entries.Any(e => e.Kind == change.Kind && e.Key == change.Key && e.State == ChangeState.Applied)) return;
        }

        Upsert(change, ChangeState.Applied);
        _logger.LogInformation("Change observed: {Kind} {Key}", change.Kind, change.Key);
    }

    /// <summary>Undoes one recorded change (e.g. "remove the service" from Settings).</summary>
    public async Task<bool> RevertAsync(IChange change, CancellationToken cancellationToken = default)
    {
        var record = Find(change.Kind, change.Key);
        if (!await TryRevert(change, cancellationToken).ConfigureAwait(false)) return false;
        if (record is not null) Remove(record.Id);
        return true;
    }

    /// <summary>
    /// Called at startup: changes left in "intent" were interrupted mid-way and are undone. An intent whose
    /// writer is still running is in progress (e.g. the app installing the service that is now starting) and is left alone.
    /// </summary>
    public async Task<IReadOnlyList<LedgerEntry>> RecoverInterruptedAsync(CancellationToken cancellationToken = default)
    {
        var pending = Entries.Where(e => e.Record.State == ChangeState.Intent && !OwnerAlive(e.Record)).Reverse().ToList();
        foreach (var entry in pending)
        {
            _logger.LogWarning("Interrupted change found: {Kind} {Key}; undoing", entry.Record.Kind, entry.Record.Key);
            if (entry.Change is null || await TryRevert(entry.Change, cancellationToken).ConfigureAwait(false)) Remove(entry.Record.Id);
        }

        return pending;
    }

    /// <summary>Newest first; a failing step does not stop the rest. Failed entries stay in the ledger.</summary>
    public async Task<RevertResult> RevertAllAsync(CancellationToken cancellationToken = default)
    {
        var reverted = new List<LedgerEntry>();
        var failed = new List<(LedgerEntry, string)>();
        foreach (var entry in Entries.AsEnumerable().Reverse())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entry.Change is null)
            {
                failed.Add((entry, "unknown change kind"));
                continue;
            }

            try
            {
                await entry.Change.RevertAsync(cancellationToken).ConfigureAwait(false);
                Remove(entry.Record.Id);
                reverted.Add(entry);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Reverting {Kind} {Key} failed", entry.Record.Kind, entry.Record.Key);
                failed.Add((entry, ex.Message));
            }
        }

        _logger.LogInformation("Revert all: {Reverted} reverted, {Failed} failed", reverted.Count, failed.Count);
        return new RevertResult(reverted, failed);
    }

    /// <summary>Drops applied entries that are no longer present (e.g. the user removed the driver another way).</summary>
    public int Prune()
    {
        var gone = Entries.Where(e => e.Record.State == ChangeState.Applied && e.Change is not null && !SafeVerify(e.Change)).ToList();
        foreach (var e in gone) Remove(e.Record.Id);
        return gone.Count;
    }

    private bool SafeVerify(IChange change)
    {
        try
        {
            return change.Verify();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Verify {Kind} failed", change.Kind);
            return true; // Unknown: keep the entry.
        }
    }

    private async Task<bool> TryRevert(IChange change, CancellationToken cancellationToken = default)
    {
        try
        {
            await change.RevertAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Reverting {Kind} {Key} failed", change.Kind, change.Key);
            return false;
        }
    }

    private ChangeRecord? Find(string kind, string key)
    {
        lock (_lock)
        {
            Refresh();
            return _file.Entries.LastOrDefault(e => e.Kind == kind && e.Key == key);
        }
    }

    private ChangeRecord Upsert(IChange change, ChangeState state)
    {
        ChangeRecord record;
        lock (_lock)
        {
            Refresh();
            _file.Entries.RemoveAll(e => e.Kind == change.Kind && e.Key == change.Key);
            record = new ChangeRecord
            {
                Kind = change.Kind,
                Key = change.Key,
                Data = new Dictionary<string, string>(change.Data),
                State = state,
                At = DateTimeOffset.UtcNow,
                OwnerPid = state == ChangeState.Intent ? Environment.ProcessId : null,
                OwnerStartedAt = state == ChangeState.Intent ? CurrentStart : null,
            };
            _file.Entries.Add(record);
            Save();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return record;
    }

    private void SetState(string id, ChangeState state)
    {
        lock (_lock)
        {
            Refresh();
            var r = _file.Entries.FirstOrDefault(e => e.Id == id);
            if (r is null) return;
            r.State = state;
            if (state == ChangeState.Applied) (r.OwnerPid, r.OwnerStartedAt) = (null, null);
            Save();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Remove(string id)
    {
        lock (_lock)
        {
            Refresh();
            if (_file.Entries.RemoveAll(e => e.Id == id) == 0) return;
            Save();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static readonly DateTimeOffset? CurrentStart = StartOf(System.Diagnostics.Process.GetCurrentProcess());

    private static DateTimeOffset? StartOf(System.Diagnostics.Process process)
    {
        try
        {
            return new DateTimeOffset(process.StartTime.ToUniversalTime(), TimeSpan.Zero);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>True when the process that wrote the intent is another process that is still running.</summary>
    private static bool OwnerAlive(ChangeRecord record)
    {
        if (record.OwnerPid is not { } pid || pid == Environment.ProcessId) return false;
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(pid);
            if (process.HasExited) return false;
            var started = StartOf(process);
            // Unknown start time (no access): assume it is the owner rather than undo someone's change.
            return started is null || record.OwnerStartedAt is null
                || Math.Abs((started.Value - record.OwnerStartedAt.Value).TotalSeconds) < 2;
        }
        catch (ArgumentException)
        {
            return false; // No such process.
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Picks up what the other process (app or service) wrote since the last read.</summary>
    private void Refresh()
    {
        if (File.Exists(_path) || File.Exists(BackupPath)) _file = Load();
    }

    private void Save()
    {
        if (File.Exists(_path)) File.Copy(_path, BackupPath, overwrite: true);
        AtomicFile.WriteJson(_path, _file);
    }

    private LedgerFile Load()
    {
        foreach (var candidate in new[] { _path, BackupPath })
        {
            try
            {
                if (!File.Exists(candidate)) continue;
                var file = AtomicFile.ReadJson<LedgerFile>(candidate);
                if (file is not null)
                {
                    if (candidate != _path) _logger.LogWarning("Ledger was damaged; using the backup copy");
                    return file;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Ledger {File} could not be read", Path.GetFileName(candidate));
            }
        }

        return new LedgerFile();
    }
}

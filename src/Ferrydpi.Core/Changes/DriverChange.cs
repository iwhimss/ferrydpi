using Ferrydpi.Core.Platform;

namespace Ferrydpi.Core.Changes;

/// <summary>
/// winws registers and loads the WinDivert driver itself when it starts; we only note that it may be present.
/// Reverting removes the service (it unloads once nothing uses it).
/// </summary>
public sealed class DriverChange(WinDivertService driver) : IChange
{
    public const string KindName = "windivert-driver";

    public string Kind => KindName;

    public string Key => "WinDivert";

    public IReadOnlyDictionary<string, string> Data { get; } = new Dictionary<string, string>();

    public Task ApplyAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RevertAsync(CancellationToken cancellationToken = default)
    {
        if (driver.Overall() == DriverState.NotInstalled) return Task.CompletedTask;
        if (!driver.Clean()) throw new InvalidOperationException("The WinDivert service could not be removed (in use or not elevated).");
        return Task.CompletedTask;
    }

    public bool Verify() => driver.Overall() != DriverState.NotInstalled;

    public ChangeText Describe() => new("Change_" + KindName);
}

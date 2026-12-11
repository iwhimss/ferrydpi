using System.IO.Pipes;
using System.Security.Principal;

namespace Ferrydpi.Core.Lifecycle;

/// <summary>
/// Ensures one Ferrydpi UI per machine. A second launch asks the first one to show its window and exits.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Global\Ferrydpi.SingleInstance";
    private const string ActivateMessage = "activate";

    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _cts = new();
    private readonly string _pipeName;

    private SingleInstance(Mutex mutex, bool isFirst, string pipeName)
    {
        _mutex = mutex;
        IsFirstInstance = isFirst;
        _pipeName = pipeName;
    }

    public bool IsFirstInstance { get; }

    public event EventHandler? ActivationRequested;

    /// <summary>Passed when the app restarts itself; the new process waits for the old one to exit.</summary>
    public const string RestartedArgument = "--restarted";

    public static SingleInstance Acquire(TimeSpan? waitForPrevious = null)
    {
        var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew && waitForPrevious is { } wait)
        {
            try
            {
                createdNew = mutex.WaitOne(wait);
            }
            catch (AbandonedMutexException)
            {
                createdNew = true;
            }
        }

        var sid = WindowsIdentity.GetCurrent().User?.Value ?? "user";
        return new SingleInstance(mutex, createdNew, $"Ferrydpi.Activate.{sid}");
    }

    /// <summary>Called by the first instance: listens for activation requests.</summary>
    public void StartListening()
    {
        _ = Task.Run(async () =>
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(
                        _pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    await server.WaitForConnectionAsync(_cts.Token);
                    using var reader = new StreamReader(server);
                    var line = await reader.ReadLineAsync(_cts.Token);
                    if (line == ActivateMessage)
                    {
                        ActivationRequested?.Invoke(this, EventArgs.Empty);
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (IOException)
                {
                    await Task.Delay(200);
                }
            }
        });
    }

    /// <summary>Called by a second instance: asks the first one to come to the front.</summary>
    public bool SignalFirstInstance()
    {
        try
        {
            using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out);
            client.Connect(1500);
            using var writer = new StreamWriter(client) { AutoFlush = true };
            writer.WriteLine(ActivateMessage);
            return true;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        if (IsFirstInstance)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }
        }

        _mutex.Dispose();
        _cts.Dispose();
    }
}

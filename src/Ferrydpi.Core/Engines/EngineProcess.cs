using System.Diagnostics;

namespace Ferrydpi.Core.Engines;

/// <summary>A running engine process. Abstracted so the engine state machine can be tested without winws.</summary>
public interface IEngineProcess : IDisposable
{
    int Id { get; }

    bool HasExited { get; }

    int ExitCode { get; }

    event EventHandler? Exited;

    event EventHandler<string>? OutputLine;

    void Kill();

    Task WaitForExitAsync(CancellationToken cancellationToken);
}

public interface IEngineProcessFactory
{
    IEngineProcess Start(string fileName, IReadOnlyList<string> arguments, string workingDirectory);
}

/// <summary>Starts real processes hidden, inside a kill-on-close job object.</summary>
public sealed class EngineProcessFactory : IEngineProcessFactory, IDisposable
{
    private readonly Lazy<ProcessJob> _job = new(() => new ProcessJob());

    public IEngineProcess Start(string fileName, IReadOnlyList<string> arguments, string workingDirectory)
    {
        var info = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
        };
        foreach (var arg in arguments)
        {
            info.ArgumentList.Add(arg);
        }

        var process = new Process { StartInfo = info, EnableRaisingEvents = true };
        var wrapper = new RealEngineProcess(process);
        process.Start();
        try
        {
            _job.Value.Add(process);
        }
        catch
        {
            process.Kill(entireProcessTree: true);
            process.Dispose();
            throw;
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return wrapper;
    }

    public void Dispose()
    {
        if (_job.IsValueCreated)
        {
            _job.Value.Dispose();
        }
    }

    private sealed class RealEngineProcess : IEngineProcess
    {
        private readonly Process _process;

        public RealEngineProcess(Process process)
        {
            _process = process;
            _process.Exited += (_, _) => Exited?.Invoke(this, EventArgs.Empty);
            _process.OutputDataReceived += (_, e) => { if (e.Data is not null) OutputLine?.Invoke(this, e.Data); };
            _process.ErrorDataReceived += (_, e) => { if (e.Data is not null) OutputLine?.Invoke(this, e.Data); };
        }

        public event EventHandler? Exited;

        public event EventHandler<string>? OutputLine;

        public int Id => _process.Id;

        public bool HasExited => _process.HasExited;

        public int ExitCode => _process.ExitCode;

        public void Kill()
        {
            try
            {
                if (!_process.HasExited) _process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }
        }

        public Task WaitForExitAsync(CancellationToken cancellationToken) => _process.WaitForExitAsync(cancellationToken);

        public void Dispose() => _process.Dispose();
    }
}

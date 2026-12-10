using Serilog.Core;
using Serilog.Events;

namespace Ferrydpi.Core.Logging;

public enum LogLevelKind { Debug, Info, Warning, Error }

public sealed record LogEntry(DateTimeOffset Timestamp, LogLevelKind Level, string Source, string Message);

/// <summary>
/// In-memory ring of the most recent (already masked) log entries.
/// The log screen and the diagnostic report read from here.
/// </summary>
public sealed class LogRing : ILogEventSink
{
    private readonly LogEntry[] _buffer;
    private readonly object _gate = new();
    private readonly LogMasker _masker;
    private int _next;
    private int _count;

    public LogRing(LogMasker masker, int capacity = 2000)
    {
        _masker = masker;
        _buffer = new LogEntry[capacity];
    }

    public event EventHandler<LogEntry>? EntryAdded;

    public void Emit(LogEvent logEvent)
    {
        var source = logEvent.Properties.TryGetValue("SourceContext", out var ctx)
            ? ShortSource(ctx.ToString().Trim('"'))
            : "app";
        var message = logEvent.RenderMessage();
        if (logEvent.Exception is not null)
        {
            message += " | " + logEvent.Exception.GetType().Name + ": " + logEvent.Exception.Message;
        }

        var entry = new LogEntry(logEvent.Timestamp, Map(logEvent.Level), source, _masker.Apply(message));
        lock (_gate)
        {
            _buffer[_next] = entry;
            _next = (_next + 1) % _buffer.Length;
            _count = Math.Min(_count + 1, _buffer.Length);
        }

        EntryAdded?.Invoke(this, entry);
    }

    public IReadOnlyList<LogEntry> Snapshot()
    {
        lock (_gate)
        {
            var result = new List<LogEntry>(_count);
            var start = (_next - _count + _buffer.Length) % _buffer.Length;
            for (var i = 0; i < _count; i++)
            {
                result.Add(_buffer[(start + i) % _buffer.Length]);
            }

            return result;
        }
    }

    internal static string ShortSource(string sourceContext)
    {
        var dot = sourceContext.LastIndexOf('.');
        return dot >= 0 ? sourceContext[(dot + 1)..] : sourceContext;
    }

    private static LogLevelKind Map(LogEventLevel level) => level switch
    {
        LogEventLevel.Verbose or LogEventLevel.Debug => LogLevelKind.Debug,
        LogEventLevel.Information => LogLevelKind.Info,
        LogEventLevel.Warning => LogLevelKind.Warning,
        _ => LogLevelKind.Error,
    };
}

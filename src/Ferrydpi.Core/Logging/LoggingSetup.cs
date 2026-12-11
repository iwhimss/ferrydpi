using Ferrydpi.Core.Paths;
using Serilog;
using Serilog.Events;
using Serilog.Formatting;

namespace Ferrydpi.Core.Logging;

public static class LoggingSetup
{
    public const string FilePrefix = "ferrydpi-";

    public const string ServiceFilePrefix = "ferrydpi-service-";

    /// <summary>Builds the Serilog logger: rolling masked file + in-memory ring.</summary>
    public static Serilog.ILogger Create(AppPaths paths, LogRing ring, LogMasker masker, bool debug, string filePrefix = FilePrefix)
    {
        paths.EnsureCreated();
        return new LoggerConfiguration()
            .MinimumLevel.Is(debug ? LogEventLevel.Debug : LogEventLevel.Information)
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System.Net.Http", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.File(
                new MaskingTextFormatter(masker),
                Path.Combine(paths.LogsDirectory, filePrefix + ".log"),
                rollingInterval: RollingInterval.Day,
                fileSizeLimitBytes: 10 * 1024 * 1024,
                rollOnFileSizeLimit: true,
                retainedFileCountLimit: 7,
                shared: true)
            .WriteTo.Sink(ring)
            .CreateLogger();
    }
}

/// <summary>Renders one line per event and runs the whole line through <see cref="LogMasker"/>.</summary>
public sealed class MaskingTextFormatter : ITextFormatter
{
    private readonly LogMasker _masker;

    public MaskingTextFormatter(LogMasker masker) => _masker = masker;

    public void Format(LogEvent logEvent, TextWriter output)
    {
        var level = logEvent.Level switch
        {
            LogEventLevel.Verbose or LogEventLevel.Debug => "DBG",
            LogEventLevel.Information => "INF",
            LogEventLevel.Warning => "WRN",
            _ => "ERR",
        };
        var source = logEvent.Properties.TryGetValue("SourceContext", out var ctx)
            ? LogRing.ShortSource(ctx.ToString().Trim('"'))
            : "app";
        var line = $"{logEvent.Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{level}] {source}: {logEvent.RenderMessage()}";
        if (logEvent.Exception is not null)
        {
            line += Environment.NewLine + logEvent.Exception;
        }

        output.WriteLine(_masker.Apply(line));
    }
}

using System.Windows;
using System.Windows.Threading;
using Ferrydpi.App.Localization;
using Ferrydpi.App.Services;
using Ferrydpi.Core.Lifecycle;
using Ferrydpi.Core.Localization;
using Ferrydpi.Core.Logging;
using Ferrydpi.Core.Paths;
using Ferrydpi.Core.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;

namespace Ferrydpi.App;

public partial class App : Application
{
    private SingleInstance? _singleInstance;
    private string? _maintenance;
    private IHost? _host;
    private Microsoft.Extensions.Logging.ILogger? _logger;

    public static IServiceProvider Services => ((App)Current)._host!.Services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Maintenance modes (installer, Start menu) run without a window and without the single-instance rule.
        var maintenance = _maintenance = MaintenanceCli.Parse(e.Args);
        if (maintenance is null)
        {
            _singleInstance = SingleInstance.Acquire(e.Args.Contains(SingleInstance.RestartedArgument) ? TimeSpan.FromSeconds(15) : null);
            if (!_singleInstance.IsFirstInstance)
            {
                _singleInstance.SignalFirstInstance();
                Shutdown(0);
                return;
            }
        }

        var paths = AppPaths.ForCurrentProcess();
        if (!paths.IsPortable && Core.Platform.Elevation.IsElevated && !Core.Platform.SecureDirectory.IsRestricted(paths.DataDirectory))
        {
            Core.Platform.SecureDirectory.Restrict(paths.DataDirectory);
        }

        var masker = LogMasker.ForCurrentUser;
        var ring = new LogRing(masker);
#if DEBUG
        const bool debugLogging = true;
#else
        var debugLogging = e.Args.Contains("--debug-log");
#endif
        Log.Logger = LoggingSetup.Create(paths, ring, masker, debugLogging);

        // Service installed: it owns the engine and the UI talks to it over the control pipe.
        var bootLogger = new Serilog.Extensions.Logging.SerilogLoggerFactory(Log.Logger).CreateLogger("Ferrydpi.App.EngineHost");
        // Off the UI thread: blocking the dispatcher while an await inside wants to resume on it deadlocks the start.
        var remote = maintenance is null ? Task.Run(() => EngineHostSelector.TryServiceAsync(paths, bootLogger)).GetAwaiter().GetResult() : null;

        _host = Host.CreateDefaultBuilder(e.Args)
            .UseSerilog(dispose: true)
            .ConfigureServices(services =>
            {
                services.AddSingleton(paths);
                services.AddSingleton(masker);
                services.AddSingleton(ring);
                services.AddSingleton<SettingsStore>();
                Composition.Register(services, remote);
            })
            .Build();

        _logger = Services.GetRequiredService<ILogger<App>>();
        RegisterExceptionHandlers();

        var settings = Services.GetRequiredService<SettingsStore>();
        Loc.Instance.SetLanguage(CultureSelector.Resolve(settings.Current.Language));

        _logger.LogInformation(
            "Ferrydpi {Version:l} starting. Windows {OsVersion:l}, portable={Portable}, elevated={Elevated}, engine host={Host:l}",
            typeof(App).Assembly.GetName().Version?.ToString(3) ?? "?",
            Environment.OSVersion.Version.ToString(),
            paths.IsPortable,
            Core.Platform.Elevation.IsElevated,
            remote is null ? "local" : "service");

        if (maintenance is not null)
        {
            Shutdown(MaintenanceCli.Run(maintenance, Services));
            return;
        }

        _host.Start();
        Composition.Start(this, Services, _singleInstance!, e.Args);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            if (_maintenance is null && _host is not null) Composition.Stop(Services);
            _logger?.LogInformation("Ferrydpi exiting with code {Code}", e.ApplicationExitCode);
            _host?.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            _host?.Dispose();
        }
        finally
        {
            Log.CloseAndFlush();
            _singleInstance?.Dispose();
            base.OnExit(e);
        }
    }

    private void RegisterExceptionHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            _logger?.LogCritical(args.ExceptionObject as Exception, "Unhandled exception (terminating={Terminating})", args.IsTerminating);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _logger?.LogError(args.Exception, "Unobserved task exception");
            args.SetObserved();
        };
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger?.LogError(e.Exception, "Unhandled UI exception");
        e.Handled = true;
        MessageBox.Show(
            Loc.Format("Error_Unexpected_Body", e.Exception.Message),
            Loc.Get("Error_Unexpected_Title"),
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }
}

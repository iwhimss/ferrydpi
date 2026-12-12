using System.Net.Http;
using System.Windows;
using Ferrydpi.App.Services;
using Ferrydpi.App.ViewModels;
using Ferrydpi.Core;
using Ferrydpi.Core.Apps;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Diagnostics;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Engines.ByeDpi;
using Ferrydpi.Core.Engines.Zapret;
using Ferrydpi.Core.Finder;
using Ferrydpi.Core.Lifecycle;
using Ferrydpi.Core.Logging;
using Ferrydpi.Core.Network;
using Ferrydpi.Core.Paths;
using Ferrydpi.Core.Platform;
using Ferrydpi.Core.Changes;
using Ferrydpi.Core.Probes;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Security;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Strategies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ferrydpi.App;

/// <summary>Service registration and startup wiring, kept out of App.xaml.cs so phases can extend it.</summary>
internal static class Composition
{
    public static void Register(IServiceCollection services, Ferrydpi.Core.Ipc.RemoteConnection? service = null)
    {
        services.AddFerrydpiCore($"Ferrydpi/{AppActions.Version}");

        // App
        if (service is not null) services.AddSingleton<IConnection>(service);
        else services.AddSingleton<IConnection>(sp => sp.GetRequiredService<ConnectionController>());
        services.AddSingleton<ThemeManager>();
        services.AddSingleton<DialogService>();
        services.AddSingleton<AppActions>();
        services.AddSingleton<HomeViewModel>();
        services.AddSingleton<ProfilesViewModel>();
        services.AddSingleton<HelpViewModel>();
        services.AddSingleton<FinderViewModel>();
        services.AddSingleton<LogsViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton(sp =>
        {
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"Ferrydpi/{AppActions.Version}");
            return new Ferrydpi.Core.Updates.UpdateChecker(http, sp.GetRequiredService<SignatureVerifier>(), sp.GetRequiredService<SettingsStore>(),
                sp.GetRequiredService<AppPaths>().State("update-check.json"), Ferrydpi.Core.Updates.SemVersion.Parse(AppActions.Version),
                sp.GetRequiredService<ILogger<Ferrydpi.Core.Updates.UpdateChecker>>());
        });
        services.AddSingleton(sp =>
        {
            // Downloads can take minutes; the stream is read in chunks so no overall timeout.
            var http = new HttpClient { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"Ferrydpi/{AppActions.Version}");
            var paths = sp.GetRequiredService<AppPaths>();
            return new Ferrydpi.Core.Updates.UpdateDownloader(http, System.IO.Path.Combine(paths.CacheDirectory, "updates"),
                restrictAccess: !paths.IsPortable && Elevation.IsElevated, sp.GetRequiredService<ILogger<Ferrydpi.Core.Updates.UpdateDownloader>>());
        });
        services.AddSingleton<UpdateCoordinator>();
        services.AddSingleton<AboutViewModel>();
        services.AddSingleton<FirstRunViewModel>();
        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<ShellWindow>();
        services.AddSingleton<LifecycleService>();
    }

    public static void Start(Application app, IServiceProvider services, SingleInstance singleInstance, string[] args)
    {
        services.GetRequiredService<AppPaths>().EnsureCreated();
        services.GetRequiredService<ThemeManager>().Apply();
        var shell = services.GetRequiredService<ShellWindow>();
        app.MainWindow = shell;
        services.GetRequiredService<RemoteStrategySource>().Start();
        services.GetRequiredService<LifecycleService>().Start();
        services.GetRequiredService<UpdateCoordinator>().OnStarted(args);
        if (!args.Contains("--snap")) services.GetRequiredService<Ferrydpi.Core.Updates.UpdateChecker>().Start();
        singleInstance.ActivationRequested += (_, _) => app.Dispatcher.Invoke(shell.BringToFront);
        singleInstance.StartListening();
        // Started by the sign-in task: stay in the tray and connect with the saved strategy.
        var tray = args.Contains("--tray");
        if (!tray) shell.Show();
        var connection = services.GetRequiredService<IConnection>();
        if (tray && connection.Host == "local" && connection.HasSavedStrategy && connection.Status.State == ConnectionState.Stopped)
        {
            _ = connection.StartAsync();
        }
#if DEBUG
        var snap = Array.IndexOf(args, "--snap");
        if (snap >= 0 && snap + 1 < args.Length)
        {
            _ = SnapshotRunner.RunAsync(shell, services.GetRequiredService<ShellViewModel>(), services.GetRequiredService<SettingsStore>(),
                services.GetRequiredService<ThemeManager>(), services.GetRequiredService<Ferrydpi.Core.Updates.UpdateChecker>(), args[snap + 1]);
        }
#endif
    }

    public static void Stop(IServiceProvider services)
    {
        // The job object kills winws anyway; stopping first keeps the log tidy.
        // In service mode the service keeps running; only the pipe is closed.
        if (services.GetService<IConnection>() is Ferrydpi.Core.Ipc.RemoteConnection remote) remote.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(2));
        else if (services.GetService<ConnectionController>() is { } local)
        {
            local.StopAsync().Wait(TimeSpan.FromSeconds(3));
            local.ShutdownDnsAsync().Wait(TimeSpan.FromSeconds(10)); // the forwarder dies with this process
        }
        services.GetService<EngineProcessFactory>()?.Dispose();
        var lifecycle = services.GetService<LifecycleService>();
        lifecycle?.Dispose();
        lifecycle?.MarkCleanExit();
    }
}

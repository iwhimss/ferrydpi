using Ferrydpi.Core.Apps;
using Ferrydpi.Core.Changes;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Diagnostics;
using Ferrydpi.Core.Engines.ByeDpi;
using Ferrydpi.Core.Engines.Zapret;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Finder;
using Ferrydpi.Core.Lifecycle;
using Ferrydpi.Core.Logging;
using Ferrydpi.Core.Network;
using Ferrydpi.Core.Paths;
using Ferrydpi.Core.Platform;
using Ferrydpi.Core.Probes;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Security;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Strategies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net.Http;

namespace Ferrydpi.Core;

/// <summary>Registrations shared by the app (local engine) and the Windows service.</summary>
public static class CoreServices
{
    /// <summary>Expects <see cref="AppPaths"/>, <see cref="LogMasker"/> and <see cref="SettingsStore"/> to be registered by the host.</summary>
    public static IServiceCollection AddFerrydpiCore(this IServiceCollection services, string userAgent)
    {
        services.AddSingleton(sp => new EngineIntegrity(sp.GetRequiredService<AppPaths>().EnginesDirectory));
        services.AddSingleton(sp => new HostlistWriter(sp.GetRequiredService<AppPaths>().HostlistDirectory));
        services.AddSingleton(_ => new ConflictDetector());
        services.AddSingleton<EngineProcessFactory>();
        services.AddSingleton<IEngineProcessFactory>(sp => sp.GetRequiredService<EngineProcessFactory>());
        services.AddSingleton<ZapretEngine>(sp => new ZapretEngine(
            sp.GetRequiredService<EngineIntegrity>(),
            sp.GetRequiredService<HostlistWriter>(),
            sp.GetRequiredService<ConflictDetector>(),
            sp.GetRequiredService<IEngineProcessFactory>(),
            sp.GetRequiredService<ILogger<ZapretEngine>>()));
        services.AddSingleton<IEngine>(sp => sp.GetRequiredService<ZapretEngine>());
        services.AddSingleton(sp => new ByeDpiEngine(
            sp.GetRequiredService<EngineIntegrity>(),
            sp.GetRequiredService<IEngineProcessFactory>(),
            sp.GetRequiredService<ILogger<ByeDpiEngine>>()));
        services.AddSingleton<IEngine>(sp => sp.GetRequiredService<ByeDpiEngine>());
        services.AddSingleton(sp => new DiscordLauncher(sp.GetRequiredService<ILogger<DiscordLauncher>>()));
        services.AddSingleton(sp => new StrategyCatalog(sp.GetRequiredService<ILogger<StrategyCatalog>>()));
        services.AddSingleton(sp => new ProfileStore(System.IO.Path.Combine(sp.GetRequiredService<AppPaths>().DataDirectory, "profiles")));
        services.AddSingleton(_ => new SignatureVerifier());
        services.AddSingleton(sp =>
        {
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
            return new RemoteStrategySource(http, sp.GetRequiredService<StrategyCatalog>(), sp.GetRequiredService<SignatureVerifier>(),
                sp.GetRequiredService<SettingsStore>(), sp.GetRequiredService<AppPaths>().Cache("strategies.json"),
                sp.GetRequiredService<ILogger<RemoteStrategySource>>());
        });
        services.AddSingleton<OperatorCatalog>();
        services.AddSingleton(sp => new StrategyMemory(sp.GetRequiredService<AppPaths>().State("strategy-memory.json")));
        services.AddSingleton(sp =>
        {
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
            return new AsnResolver(http, sp.GetRequiredService<SettingsStore>(), sp.GetRequiredService<OperatorCatalog>(),
                sp.GetRequiredService<AppPaths>().State("asn-cache.json"), sp.GetRequiredService<ILogger<AsnResolver>>());
        });
        services.AddSingleton<IProbe, DnsProbe>();
        services.AddSingleton<IProbe, TlsProbe>();
        services.AddSingleton<IProbe, HttpsProbe>();
        services.AddSingleton<IProbe, GatewayProbe>();
        services.AddSingleton<IProbe, VoiceProbe>();
        services.AddSingleton(sp => new StrategyFinder(
            sp.GetServices<IEngine>(), sp.GetRequiredService<StrategyCatalog>(), sp.GetServices<IProbe>(),
            sp.GetRequiredService<StrategyMemory>(), sp.GetRequiredService<ILogger<StrategyFinder>>()));
        services.AddSingleton<ConnectionController>();
        services.AddSingleton<WinDivertService>();
        services.AddSingleton(sp => new ChangeKinds()
            .Register(DriverChange.KindName, _ => new DriverChange(sp.GetRequiredService<WinDivertService>()))
            .Register(ServiceChange.KindName, d => new ServiceChange(d["exe"]))
            .Register(ScheduledTaskChange.KindName, d => new ScheduledTaskChange(d["exe"], d["user"])));
        services.AddSingleton(sp => new ChangeLedger(sp.GetRequiredService<AppPaths>().State("ledger.json"),
            sp.GetRequiredService<ChangeKinds>(), sp.GetRequiredService<ILogger<ChangeLedger>>()));
        services.AddSingleton(sp => new SessionStateStore(sp.GetRequiredService<AppPaths>().State("session.json")));
        services.AddSingleton(sp => new StartupRecovery(
            sp.GetRequiredService<AppPaths>().EnginesDirectory,
            sp.GetRequiredService<WinDivertService>().Overall,
            sp.GetRequiredService<ILogger<StartupRecovery>>()));
        services.AddSingleton(sp => new DiagnosticReportBuilder(sp.GetRequiredService<AppPaths>().LogsDirectory, sp.GetRequiredService<LogMasker>()));
        services.AddSingleton<Maintenance.SystemMaintenance>();
        return services;
    }
}

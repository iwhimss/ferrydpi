using Ferrydpi.Core;
using Ferrydpi.Core.Logging;
using Ferrydpi.Core.Paths;
using Ferrydpi.Core.Settings;
using Ferrydpi.Service;
using Serilog;

// Runs only as an installed Windows service ("FerrydpiService", LocalSystem), from the install folder.
var paths = AppPaths.ForCurrentProcess();

// Standard users may create files in new %ProgramData% subfolders by default; the service reads its state from here.
if (!paths.IsPortable && !Ferrydpi.Core.Platform.SecureDirectory.IsRestricted(paths.DataDirectory)) Ferrydpi.Core.Platform.SecureDirectory.Restrict(paths.DataDirectory);
var masker = LogMasker.ForCurrentUser;
var ring = new LogRing(masker);
Log.Logger = LoggingSetup.Create(paths, ring, masker, args.Contains("--debug-log"), LoggingSetup.ServiceFilePrefix);

try
{
    var builder = Host.CreateApplicationBuilder(args);
    builder.Services.AddWindowsService(o => o.ServiceName = FerrydpiWorker.ServiceName);
    builder.Services.AddSerilog();
    builder.Services.AddSingleton(paths);
    builder.Services.AddSingleton(masker);
    builder.Services.AddSingleton(ring);
    builder.Services.AddSingleton<SettingsStore>();
    builder.Services.AddFerrydpiCore($"Ferrydpi/{typeof(FerrydpiWorker).Assembly.GetName().Version?.ToString(3) ?? "?"}");
    builder.Services.AddHostedService<FerrydpiWorker>();
    builder.Build().Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Service terminated");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

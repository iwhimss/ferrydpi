using System.IO;
using System.Windows;
using Ferrydpi.App.Localization;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Paths;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Updates;
using Microsoft.Extensions.Logging;

namespace Ferrydpi.App.Services;

public enum UpdatePhase { Idle, Downloading, Installing, Failed }

/// <summary>
/// App side of updates: downloads the asset that fits this copy (installer or portable zip), stops the engine,
/// leaves a hand-over note and gives control to the installer or the portable updater. Also finishes a hand-over
/// at start (reconnect, tell the updater the new version is up).
/// </summary>
public sealed class UpdateCoordinator(
    UpdateChecker checker,
    UpdateDownloader downloader,
    AppPaths paths,
    IConnection connection,
    SettingsStore settings,
    DialogService dialogs,
    ILogger<UpdateCoordinator> logger)
{
    public UpdatePhase Phase { get; private set; }

    public double Progress { get; private set; }

    /// <summary>Resource key of the last failure.</summary>
    public string? ErrorKey { get; private set; }

    public UpdateChecker Checker => checker;

    public event EventHandler? Changed;

    private string ResumePath => paths.State(UpdateResume.FileName);

    private string OkPath => paths.State(UpdateResume.OkFileName);

    public string AssetKind => paths.IsPortable ? UpdateAssetKind.Portable : UpdateAssetKind.Installer;

    /// <summary>Called once the app is up. Returns true when this start follows an update.</summary>
    public void OnStarted(string[] args)
    {
        var resume = UpdateApplier.TakeResume(ResumePath, logger);
        if (args.Contains("--updated") || resume is not null)
        {
            // The portable updater keeps the backup until it sees this file.
            try
            {
                File.WriteAllText(OkPath, AppActions.Version);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Cannot confirm the update start");
            }

            logger.LogInformation("Started after update {From} -> {To}", resume?.FromVersion, AppActions.Version);
            downloader.Clean();
            if (resume is { WasRunning: true } && connection.Host == "local" && connection.HasSavedStrategy && connection.Status.State == ConnectionState.Stopped)
            {
                _ = connection.StartAsync();
            }
        }

        if (args.Contains("--update-failed"))
        {
            logger.LogWarning("The update did not start; the previous version was restored");
            _ = dialogs.ShowAsync(new DialogRequest
            {
                Title = Loc.Get("Update_Failed_Title"),
                Body = Loc.Get("Update_RolledBack"),
                ConfirmText = Loc.Get("Common_Ok"),
            });
        }
    }

    public void Skip(UpdateManifest manifest)
    {
        settings.Update(s => s.SkippedUpdateVersion = manifest.Version);
        _ = checker.CheckAsync(manual: false);
    }

    public async Task InstallAsync(UpdateManifest manifest)
    {
        if (Phase is UpdatePhase.Downloading or UpdatePhase.Installing) return;
        var asset = manifest.Asset(AssetKind);
        if (asset is null)
        {
            AppActions.OpenUrl($"{AppActions.RepositoryUrl}/releases/tag/v{manifest.Version}");
            return;
        }

        ErrorKey = null;
        Set(UpdatePhase.Downloading, 0);
        VerifiedFile? file = null;
        try
        {
            downloader.Clean(keepVersion: manifest.Version);
            var progress = new Progress<double>(p => HomeViewModelOnUi(() => Set(UpdatePhase.Downloading, p)));
            file = await downloader.DownloadAsync(asset, progress);
            Set(UpdatePhase.Installing, 1);

            var wasRunning = connection.Status.State is ConnectionState.Connected or ConnectionState.Starting;
            string? staged = null;
            if (paths.IsPortable)
            {
                var zip = file;
                staged = await Task.Run(() => UpdateApplier.StagePortable(zip, Path.Combine(downloader.Directory, $"staging-{manifest.Version}")));
            }

            // The installer stops and restarts the service itself; a local engine stops with this app.
            if (connection.Host == "local") await connection.StopAsync();
            UpdateApplier.WriteResume(ResumePath, new UpdateResume
            {
                FromVersion = AppActions.Version,
                ToVersion = manifest.Version,
                WasRunning = wasRunning,
                StartedAt = DateTimeOffset.Now,
            });
            File.Delete(OkPath);

            logger.LogInformation("Handing over to the {Kind} update {Version}", asset.Kind, manifest.Version);
            if (staged is not null)
            {
                UpdateApplier.StartPortableUpdater(staged, paths.AppDirectory, OkPath, Path.Combine(paths.LogsDirectory, "updater.log"));
                file.Dispose();
                file = null;
            }
            else
            {
                UpdateApplier.StartInstaller(file, Path.Combine(paths.LogsDirectory, $"setup-{manifest.Version}.log"));
                // Keep the lock until the installer has opened its own image.
                await Task.Delay(TimeSpan.FromSeconds(2));
            }

            Application.Current.Shutdown(0);
        }
        catch (UpdateVerificationException ex)
        {
            logger.LogWarning("Update rejected: {Reason}", ex.Message);
            Fail("Update_Error_Verify");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException or InvalidDataException)
        {
            logger.LogWarning(ex, "Update download failed");
            Fail("Update_Error_Download");
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            // UAC declined (Debug builds run without elevation) or the file could not start.
            logger.LogWarning(ex, "Update could not start");
            UpdateApplier.TakeResume(ResumePath);
            Fail("Update_Error_Start");
        }
        finally
        {
            file?.Dispose();
        }
    }

    private void Fail(string key)
    {
        ErrorKey = key;
        Set(UpdatePhase.Failed, 0);
    }

    private void Set(UpdatePhase phase, double progress)
    {
        Phase = phase;
        Progress = progress;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static void HomeViewModelOnUi(Action action) => ViewModels.HomeViewModel.OnUi(action);
}

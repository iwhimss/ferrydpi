using System.Diagnostics;
using System.IO.Compression;
using Ferrydpi.Core.Common;
using Microsoft.Extensions.Logging;

namespace Ferrydpi.Core.Updates;

/// <summary>Written before the app hands over to the installer/updater; read by the new version at start.</summary>
public sealed class UpdateResume
{
    public const string FileName = "update-resume.json";

    /// <summary>The portable updater waits for the new version to create this file before it drops the backup.</summary>
    public const string OkFileName = "update-ok";

    public string FromVersion { get; set; } = string.Empty;

    public string ToVersion { get; set; } = string.Empty;

    /// <summary>The engine was connected before the update: connect again with the saved strategy.</summary>
    public bool WasRunning { get; set; }

    public DateTimeOffset StartedAt { get; set; }
}

public static class UpdateApplier
{
    public const string UpdaterExe = "Ferrydpi.Updater.exe";
    public const string AppExe = "Ferrydpi.exe";

    /// <summary>
    /// Installed version: the signed installer runs silently; it stops the service, replaces the files,
    /// starts the service again and launches Ferrydpi (<c>/AUTOUPDATE=1</c>). The file stays locked until the
    /// installer process has opened it.
    /// </summary>
    public static Process StartInstaller(VerifiedFile setup, string logPath)
    {
        var psi = new ProcessStartInfo(setup.Path) { UseShellExecute = true };
        foreach (var a in new[] { "/SILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/CLOSEAPPLICATIONS", "/AUTOUPDATE=1", $"/LOG={logPath}" })
        {
            psi.ArgumentList.Add(a);
        }

        return Process.Start(psi) ?? throw new InvalidOperationException("Installer did not start");
    }

    /// <summary>
    /// Portable version, step 1 (old app still running): unpack the verified zip into a staging folder next to
    /// the downloads. Returns the folder that holds Ferrydpi.exe and Ferrydpi.Updater.exe.
    /// </summary>
    public static string StagePortable(VerifiedFile zip, string stagingDirectory)
    {
        if (Directory.Exists(stagingDirectory)) Directory.Delete(stagingDirectory, recursive: true);
        Directory.CreateDirectory(stagingDirectory);
        using (var stream = zip.OpenRead())
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            // ExtractToDirectory refuses entries that point outside the target folder.
            archive.ExtractToDirectory(stagingDirectory);
        }

        var root = stagingDirectory;
        if (!File.Exists(Path.Combine(root, AppExe)))
        {
            var dirs = Directory.GetDirectories(root);
            if (dirs.Length == 1 && Directory.GetFiles(root).Length == 0) root = dirs[0];
        }

        if (!File.Exists(Path.Combine(root, AppExe)) || !File.Exists(Path.Combine(root, UpdaterExe)))
        {
            throw new UpdateVerificationException("portable layout");
        }

        return root;
    }

    /// <summary>Portable version, step 2: the updater from the NEW version waits for us to exit, then swaps the files.</summary>
    public static Process StartPortableUpdater(string stagedRoot, string appDirectory, string okFile, string logFile)
    {
        var psi = new ProcessStartInfo(Path.Combine(stagedRoot, UpdaterExe)) { UseShellExecute = false, WorkingDirectory = stagedRoot };
        foreach (var a in new[]
                 {
                     "--pid", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                     "--source", stagedRoot, "--target", appDirectory, "--ok-file", okFile, "--log", logFile,
                 })
        {
            psi.ArgumentList.Add(a);
        }

        return Process.Start(psi) ?? throw new InvalidOperationException("Updater did not start");
    }

    public static void WriteResume(string path, UpdateResume resume) => AtomicFile.WriteJson(path, resume);

    /// <summary>Reads and removes the hand-over note. Ignores one older than an hour (a failed or abandoned update).</summary>
    public static UpdateResume? TakeResume(string path, ILogger? logger = null)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var resume = AtomicFile.ReadJson<UpdateResume>(path);
            File.Delete(path);
            return resume is not null && DateTimeOffset.Now - resume.StartedAt < TimeSpan.FromHours(1) ? resume : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            logger?.LogInformation("Update resume note ignored: {Reason}", ex.Message);
            return null;
        }
    }
}

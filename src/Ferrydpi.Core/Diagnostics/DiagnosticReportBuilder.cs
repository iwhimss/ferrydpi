using System.IO.Compression;
using System.Text;
using Ferrydpi.Core.Logging;

namespace Ferrydpi.Core.Diagnostics;

/// <summary>Everything the report needs, collected by the app at the moment the user asks for it.</summary>
public sealed record DiagnosticSnapshot(
    IReadOnlyList<KeyValuePair<string, string>> Summary,
    string ProbesJson,
    string SettingsJson);

/// <summary>
/// Builds the diagnostic zip. Only created when the user asks; never uploaded by us.
/// Every text file passes through the masker again, even though logs are already masked.
/// </summary>
public sealed class DiagnosticReportBuilder(string logsDirectory, LogMasker masker)
{
    private const int LogFileCount = 3;

    /// <summary>File names shown to the user before the report is created.</summary>
    public IReadOnlyList<string> PlannedContents() =>
        ["summary.txt", "probes.json", "settings.json", .. RecentLogs().Select(f => "logs/" + Path.GetFileName(f))];

    public void Build(string zipPath, DiagnosticSnapshot snapshot)
    {
        var temp = zipPath + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            var summary = new StringBuilder();
            foreach (var (key, value) in snapshot.Summary)
            {
                summary.Append(key).Append(": ").AppendLine(value);
            }

            Add(zip, "summary.txt", summary.ToString());
            Add(zip, "probes.json", snapshot.ProbesJson);
            Add(zip, "settings.json", snapshot.SettingsJson);
            foreach (var log in RecentLogs())
            {
                Add(zip, "logs/" + Path.GetFileName(log), ReadShared(log));
            }
        }

        File.Move(temp, zipPath, overwrite: true);
    }

    private IEnumerable<string> RecentLogs() =>
        Directory.Exists(logsDirectory)
            ? new DirectoryInfo(logsDirectory).GetFiles("*.log").OrderByDescending(f => f.LastWriteTimeUtc).Take(LogFileCount).Select(f => f.FullName)
            : [];

    private void Add(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(MaskLines(content));
    }

    private string MaskLines(string content)
    {
        var sb = new StringBuilder(content.Length);
        using var reader = new StringReader(content);
        while (reader.ReadLine() is { } line)
        {
            sb.AppendLine(masker.Apply(line));
        }

        return sb.ToString();
    }

    private static string ReadShared(string path)
    {
        // Serilog keeps today's file open; share the handle instead of failing.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}

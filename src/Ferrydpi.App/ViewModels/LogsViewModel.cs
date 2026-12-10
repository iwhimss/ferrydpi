using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ferrydpi.App.Services;
using Ferrydpi.Core.Logging;
using Ferrydpi.Core.Paths;

namespace Ferrydpi.App.ViewModels;

public sealed record LogRow(LogEntry Entry, bool IsLive)
{
    public string Time => Entry.Timestamp.LocalDateTime.ToString("HH:mm:ss");

    public string Level => Entry.Level switch
    {
        LogLevelKind.Debug => "DBG",
        LogLevelKind.Info => "INF",
        LogLevelKind.Warning => "WRN",
        _ => "ERR",
    };

    public StatusKind Kind => Entry.Level switch
    {
        LogLevelKind.Warning => StatusKind.Partial,
        LogLevelKind.Error => StatusKind.Fail,
        LogLevelKind.Info => StatusKind.Info,
        _ => StatusKind.Unknown,
    };

    public override string ToString() => $"{Entry.Timestamp:yyyy-MM-dd HH:mm:ss} [{Level}] {Entry.Source}: {Entry.Message}";
}

public enum LogFilter { All, Info, Warning, Error }

public sealed partial class LogsViewModel : ObservableObject
{
    private const int MaxRows = 2000;
    private readonly AppPaths _paths;

    [ObservableProperty] private string _search = string.Empty;
    [ObservableProperty] private LogFilter _filter = LogFilter.All;
    [ObservableProperty] private bool _copied;

    public LogsViewModel(LogRing ring, AppPaths paths)
    {
        _paths = paths;
        foreach (var e in ring.Snapshot()) Rows.Add(new LogRow(e, false));
        View = CollectionViewSource.GetDefaultView(Rows);
        View.Filter = o => Matches((LogRow)o);
        ring.EntryAdded += (_, e) => Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            Rows.Add(new LogRow(e, true));
            if (Rows.Count > MaxRows) Rows.RemoveAt(0);
        });
    }

    public ObservableCollection<LogRow> Rows { get; } = new();

    public ICollectionView View { get; }

    partial void OnSearchChanged(string value) => View.Refresh();

    partial void OnFilterChanged(LogFilter value) => View.Refresh();

    [RelayCommand]
    private async Task Copy()
    {
        var sb = new StringBuilder();
        foreach (LogRow row in View) sb.AppendLine(row.ToString());
        Clipboard.SetText(sb.ToString());
        Copied = true;
        await Task.Delay(1500);
        Copied = false;
    }

    [RelayCommand]
    private void OpenFolder() => AppActions.OpenFolder(_paths.LogsDirectory);

    private bool Matches(LogRow row)
    {
        var levelOk = Filter switch
        {
            LogFilter.Info => row.Entry.Level >= LogLevelKind.Info,
            LogFilter.Warning => row.Entry.Level >= LogLevelKind.Warning,
            LogFilter.Error => row.Entry.Level >= LogLevelKind.Error,
            _ => true,
        };
        return levelOk && (Search.Length == 0 ||
            row.Entry.Message.Contains(Search, StringComparison.OrdinalIgnoreCase) ||
            row.Entry.Source.Contains(Search, StringComparison.OrdinalIgnoreCase));
    }
}

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ferrydpi.App.Localization;
using Ferrydpi.App.Services;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Finder;
using Ferrydpi.Core.Probes;
using Ferrydpi.Core.Strategies;

namespace Ferrydpi.App.ViewModels;

/// <summary>One of the user's own strategies in the advanced panel.</summary>
public sealed record UserStrategyRow(Strategy Strategy, string Name, string Detail);

public sealed record TriedRow(string StrategyId, string Name, StatusItem Result, string Duration, string Details = "");

public sealed partial class FinderViewModel : ObservableObject
{
    private readonly IConnection _controller;
    private readonly StrategyCatalog _catalog;

    [ObservableProperty] private bool _isSearching;
    [ObservableProperty] private string _counter = "0 / 0";
    [ObservableProperty] private string _activeStrategy = string.Empty;
    [ObservableProperty] private string _timeText = string.Empty;
    [ObservableProperty] private string _summary = string.Empty;
    [ObservableProperty] private StatusItem _web = new(StatusKind.Unknown, string.Empty);
    [ObservableProperty] private StatusItem _gateway = new(StatusKind.Unknown, string.Empty);
    [ObservableProperty] private StatusItem _voice = new(StatusKind.Unknown, string.Empty);
    [ObservableProperty] private string _primaryLabel = string.Empty;
    [ObservableProperty] private bool _hasResult;
    [ObservableProperty] private bool _dnsPoisoned;

    /// <summary>"Open DNS settings" in the poisoning hint; the shell navigates.</summary>
    public event EventHandler? OpenDnsSettingsRequested;

    [RelayCommand]
    private void OpenDnsSettings() => OpenDnsSettingsRequested?.Invoke(this, EventArgs.Empty);

    public FinderViewModel(IConnection controller, StrategyCatalog catalog, Ferrydpi.Core.Settings.SettingsStore settings,
        UserStrategyStore userStrategies, Ferrydpi.Core.Network.AsnResolver asn)
    {
        _userStore = userStrategies;
        _asn = asn;
        userStrategies.Changed += (_, _) => HomeViewModel.OnUi(RefreshUserStrategies);
        RefreshUserStrategies();
        _controller = controller;
        _catalog = catalog;
        _settings = settings;
        settings.Changed += (_, _) => HomeViewModel.OnUi(() => OnPropertyChanged(nameof(Advanced)));
        controller.StatusChanged += (_, s) => HomeViewModel.OnUi(() => OnAdvancedStatus(s));
        OnAdvancedStatus(controller.Status);
        controller.StatusChanged += (_, s) => HomeViewModel.OnUi(() => UpdateState());
        controller.FinderProgressChanged += (_, p) => HomeViewModel.OnUi(() => OnProgress(p));
        controller.CandidateTested += (_, r) => HomeViewModel.OnUi(() => OnCandidate(r));
        controller.FinderCompleted += (_, r) => HomeViewModel.OnUi(() => OnCompleted(r));
        Loc.Instance.LanguageChanged += (_, _) => UpdateState();
        ResetTests();
        UpdateState();
    }

    public ObservableCollection<TriedRow> Tried { get; } = new();

    // ---------- advanced mode ----------
    private readonly Ferrydpi.Core.Settings.SettingsStore _settings;
    private StrategyProtocol _trialProtocol = StrategyProtocol.TcpTls;
    private IReadOnlyList<string> _activeIds = [];

    public bool Advanced => _settings.Current.AdvancedMode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommandDisplay))]
    private string? _command;

    public string CommandDisplay => Command ?? Loc.Get("Advanced_NoCommand");
    [ObservableProperty] private string _trialArgs = string.Empty;
    [ObservableProperty] private string? _trialResult;
    [ObservableProperty] private bool _trialBusy;

    public bool TrialTcp { get => _trialProtocol == StrategyProtocol.TcpTls; set { if (value) SetTrialProtocol(StrategyProtocol.TcpTls); } }

    public bool TrialQuic { get => _trialProtocol == StrategyProtocol.UdpQuic; set { if (value) SetTrialProtocol(StrategyProtocol.UdpQuic); } }

    public bool TrialVoice { get => _trialProtocol == StrategyProtocol.UdpVoice; set { if (value) SetTrialProtocol(StrategyProtocol.UdpVoice); } }

    private void SetTrialProtocol(StrategyProtocol protocol)
    {
        _trialProtocol = protocol;
        OnPropertyChanged(nameof(TrialTcp));
        OnPropertyChanged(nameof(TrialQuic));
        OnPropertyChanged(nameof(TrialVoice));
        FillTrialArgs();
    }

    private void OnAdvancedStatus(ConnectionStatus s)
    {
        Command = s.Command;
        var ids = s.StrategyIds ?? [];
        if (ids.SequenceEqual(_activeIds)) return;
        _activeIds = ids;
        FillTrialArgs();
    }

    /// <summary>Starts the editor from the active strategy of the chosen protocol.</summary>
    private void FillTrialArgs()
    {
        var active = _activeIds.Select(_catalog.Find).FirstOrDefault(st => st?.Protocol == _trialProtocol);
        TrialArgs = active is null ? string.Empty : string.Join(' ', active.Args);
        TrialResult = null;
    }

    // ---------- the user's own strategies ----------
    private readonly UserStrategyStore _userStore;
    private readonly Ferrydpi.Core.Network.AsnResolver _asn;

    [ObservableProperty] private bool _trialPassed;
    [ObservableProperty] private string _trialName = string.Empty;
    [ObservableProperty] private string? _userMessage;

    public ObservableCollection<UserStrategyRow> UserStrategies { get; } = new();

    public bool SearchUserStrategies
    {
        get => _settings.Current.SearchUserStrategies;
        set
        {
            _settings.Update(s => s.SearchUserStrategies = value);
            OnPropertyChanged();
        }
    }

    private void RefreshUserStrategies()
    {
        UserStrategies.Clear();
        foreach (var s in _userStore.All)
        {
            var name = s.Name?.For(Loc.Instance.LanguageCode) is { Length: > 0 } n ? n : s.Id;
            UserStrategies.Add(new UserStrategyRow(s, name, $"{s.Engine} · {s.Protocol} · {string.Join(' ', s.Args)}"));
        }
    }

    [RelayCommand]
    private async Task SaveTrial()
    {
        var id = await _controller.SaveTrialAsync(TrialName.Trim());
        _userStore.Reload(); // the service may have written the file
        TrialPassed = false;
        TrialName = string.Empty;
        UserMessage = id is null ? Loc.Get("Advanced_SaveFailed") : Loc.Get("Advanced_Saved");
    }

    [RelayCommand]
    private async Task DeleteUser(UserStrategyRow row)
    {
        await _controller.RemoveUserStrategyAsync(row.Strategy.Id);
        _userStore.Reload();
    }

    /// <summary>Copies the strategy, its last test details and the operator (ASN, never the IP) for a community report.</summary>
    [RelayCommand]
    private void ShareUser(UserStrategyRow row)
    {
        var tests = Tried.LastOrDefault(t => t.StrategyId == row.Strategy.Id)?.Details;
        var text = UserStrategyStore.Export(row.Strategy, _asn.Current?.Asn);
        if (!string.IsNullOrEmpty(tests)) text += Environment.NewLine + Environment.NewLine + tests;
        System.Windows.Clipboard.SetText(text);
        UserMessage = Loc.Get("Advanced_Copied");
    }

    [RelayCommand]
    private void ExportUser(UserStrategyRow row)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            FileName = row.Strategy.Id + UserStrategyStore.FileExtension,
            Filter = $"{Loc.Get("Advanced_FileType")}|*{UserStrategyStore.FileExtension}",
            AddExtension = true,
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            File.WriteAllText(dialog.FileName, UserStrategyStore.Export(row.Strategy));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            UserMessage = Loc.Get("Advanced_FileFailed");
        }
    }

    [RelayCommand]
    private async Task ImportUser()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = $"{Loc.Get("Advanced_FileType")}|*{UserStrategyStore.FileExtension}" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            if (new FileInfo(dialog.FileName).Length > 64 * 1024) throw new InvalidDataException("too large");
            var added = await _controller.ImportUserStrategiesAsync(await File.ReadAllTextAsync(dialog.FileName));
            _userStore.Reload();
            UserMessage = added > 0 ? Loc.Format("Advanced_Imported", added) : Loc.Get("Advanced_ImportFailed");
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            UserMessage = Loc.Get("Advanced_ImportFailed");
        }
    }

    [RelayCommand]
    private static void ReportWorking() => AppActions.OpenUrl($"{AppActions.RepositoryUrl}/issues/new?template=calisan-strateji.yml");

    [RelayCommand]
    private void CopyCommand()
    {
        if (Command is { Length: > 0 } c) System.Windows.Clipboard.SetText(c);
    }

    [RelayCommand]
    private async Task TryArgs()
    {
        var args = TrialArgs.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (args.Length == 0 || TrialBusy) return;
        TrialBusy = true;
        TrialResult = Loc.Get("Advanced_Trying");
        try
        {
            var ok = await _controller.TryStrategyAsync(_trialProtocol, args);
            TrialPassed = ok;
            TrialResult = Loc.Get(ok ? "Advanced_TryPassed" : "Advanced_TryFailed");
        }
        finally
        {
            TrialBusy = false;
        }
    }

    [RelayCommand]
    private async Task Primary()
    {
        if (_controller.IsSearching)
        {
            _controller.CancelSearch();
            return;
        }

        ExplainSkipped(await _controller.SearchAsync(fullScan: false));
    }

    [RelayCommand]
    private async Task SearchBetter() => ExplainSkipped(await _controller.SearchAsync(fullScan: true));

    /// <summary>No result at all means the search did not run (game mode keeps the engine off): say so.</summary>
    private void ExplainSkipped(Ferrydpi.Core.Finder.FinderResult? result)
    {
        if (result is not null || _controller.Status.GameMode is not { } game) return;
        HasResult = false;
        Summary = Loc.Format("Finder_GameSkipped", game);
    }

    private void UpdateState()
    {
        IsSearching = _controller.Status.State == ConnectionState.Searching;
        PrimaryLabel = Loc.Get(IsSearching ? "Finder_Cancel" : "Finder_Start");
        if (IsSearching && Tried.Count > 0 && _controller.LastFinderResult is null) return;
    }

    private void OnProgress(FinderProgress p)
    {
        if (p.Phase == FinderPhase.Baseline)
        {
            Tried.Clear();
            ResetTests();
            HasResult = false;
            Summary = Loc.Get("Finder_Baseline");
            ActiveStrategy = string.Empty;
            Counter = "0 / 0";
        }
        else if (p.Phase == FinderPhase.Tcp)
        {
            Counter = $"{p.Index} / {p.Count}";
            ActiveStrategy = p.StrategyId ?? string.Empty;
            Summary = Loc.Get("Finder_Trying");
        }

        TimeText = p.Remaining is { } r && r > TimeSpan.Zero
            ? Loc.Format("Finder_Time_Remaining", Format(p.Elapsed), Format(r))
            : Loc.Format("Finder_Time", Format(p.Elapsed));
    }

    private void OnCandidate(CandidateReport r)
    {
        var name = _catalog.Find(r.StrategyId)?.Name?.For(Loc.Instance.LanguageCode) ?? r.StrategyId;
        var result = r.AllPassed ? new StatusItem(StatusKind.Ok, Loc.Get("Finder_Passed"))
            : r.PassedCount > 0 ? new StatusItem(StatusKind.Partial, Loc.Format("Finder_PassedSome", r.PassedCount, r.Probes.Count))
            : new StatusItem(StatusKind.Fail, Loc.Get("Finder_Failed"));
        var duration = r.Probes.Count > 0 ? $"{r.Probes.Max(p => p.Duration).TotalSeconds:0.0} s" : "-";
        var details = string.Join("\n", r.Probes.Select(p => $"{p.Kind,-8} {p.Outcome,-8} {p.Duration.TotalMilliseconds,6:0} ms  {p.Reason}"));
        Tried.Add(new TriedRow(r.StrategyId, name, result, duration, details));
        ShowTests(r.Probes);
    }

    private void OnCompleted(FinderResult r)
    {
        HasResult = true;
        DnsPoisoned = r.DnsPoisoned && _controller.Dns.State != Ferrydpi.Core.Dns.DnsProtectionState.On;
        Summary = Loc.Get("Finder_Outcome_" + r.Outcome);
        if (r.Probes.Count > 0) ShowTests(r.Probes);
        Voice = r.Strategies.Voice is null
            ? new StatusItem(StatusKind.Unknown, Loc.Get("Status_Voice_Off"))
            : new StatusItem(StatusKind.Info, Loc.Get("Status_Voice_Unverified"));
        ActiveStrategy = string.Join("  +  ", r.Strategies.Ids);
        TimeText = Loc.Format("Finder_Time", Format(r.Elapsed));
        UpdateState();
    }

    private void ShowTests(IReadOnlyList<ProbeResult> probes)
    {
        StatusItem Of(params ProbeKind[] kinds)
        {
            var list = probes.Where(p => kinds.Contains(p.Kind)).ToList();
            if (list.Count == 0) return new StatusItem(StatusKind.Unknown, Loc.Get("Finder_Test_None"));
            if (list.All(p => p.Passed)) return new StatusItem(StatusKind.Ok, Loc.Get("Finder_Test_Pass"));
            var failed = list.First(p => !p.Passed);
            return new StatusItem(StatusKind.Fail, Loc.Format("Finder_Test_Fail", Reason(failed.Reason)));
        }

        Web = Of(ProbeKind.Tls, ProbeKind.Https);
        Gateway = Of(ProbeKind.Gateway);
    }

    private void ResetTests()
    {
        Web = new StatusItem(StatusKind.Unknown, Loc.Get("Finder_Test_Waiting"));
        Gateway = new StatusItem(StatusKind.Unknown, Loc.Get("Finder_Test_Waiting"));
        Voice = new StatusItem(StatusKind.Unknown, Loc.Get("Status_Voice_Waiting"));
    }

    private static string Reason(string code) => Loc.Get("Reason_" + code) is var s && !s.StartsWith('[') ? s : code;

    private static string Format(TimeSpan t) => t.TotalMinutes >= 1 ? $"{(int)t.TotalMinutes}:{t.Seconds:00}" : $"0:{t.Seconds:00}";
}

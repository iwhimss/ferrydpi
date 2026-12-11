using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ferrydpi.App.Localization;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Finder;
using Ferrydpi.Core.Probes;
using Ferrydpi.Core.Strategies;

namespace Ferrydpi.App.ViewModels;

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

    public FinderViewModel(IConnection controller, StrategyCatalog catalog, Ferrydpi.Core.Settings.SettingsStore settings)
    {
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

    [ObservableProperty] private string? _command;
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

        await _controller.SearchAsync(fullScan: false);
    }

    [RelayCommand]
    private Task SearchBetter() => _controller.SearchAsync(fullScan: true);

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

using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ferrydpi.App.Controls;
using Ferrydpi.App.Localization;
using Ferrydpi.App.Services;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Engines;
using Ferrydpi.Core.Network;
using Ferrydpi.Core.Settings;

namespace Ferrydpi.App.ViewModels;

public enum ErrorAction { None, Retry, Research, RestartElevated, CleanDriver, Report, RestartApp, OpenHelp, OpenDnsSettings }

public sealed partial class HomeViewModel : ObservableObject
{
    private readonly IConnection _controller;
    private readonly AsnResolver _asn;
    private readonly AppActions _actions;
    private readonly SettingsStore _settings;
    private ErrorAction _errorAction;

    [ObservableProperty] private SceneState _scene;
    [ObservableProperty] private string _title = string.Empty;
    [ObservableProperty] private string _detail = string.Empty;
    [ObservableProperty] private string _primaryLabel = string.Empty;
    [ObservableProperty] private Geometry? _primaryIcon;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private StatusItem _messages = new(StatusKind.Unknown, string.Empty);
    [ObservableProperty] private StatusItem _voice = new(StatusKind.Unknown, string.Empty);
    [ObservableProperty] private string _operatorText = string.Empty;
    [ObservableProperty] private bool _showVoiceQuestion;
    [ObservableProperty] private bool _showErrorAction;
    [ObservableProperty] private string _errorActionLabel = string.Empty;
    [ObservableProperty] private bool _showStartAnyway;
    [ObservableProperty] private Geometry? _detailIcon;
    [ObservableProperty] private Brush? _detailBrush;
    [ObservableProperty] private bool _showOpenDiscord;
    [ObservableProperty] private bool _showModeToggle;
    [ObservableProperty] private string _modeToggleLabel = string.Empty;
    [ObservableProperty] private string _modeText = string.Empty;
    private bool _safeModeSuggested;

    public HomeViewModel(IConnection controller, AsnResolver asn, AppActions actions, ThemeManager theme, SettingsStore settings,
        Ferrydpi.Core.Platform.DefenderHistory defender, Ferrydpi.Core.Paths.AppPaths paths)
    {
        DefenderCheck = () => defender.QuarantinedIn(paths.EnginesDirectory);
        _controller = controller;
        _asn = asn;
        _actions = actions;
        _settings = settings;
        controller.StatusChanged += (_, _) => OnUi(Refresh);
        controller.StatusChanged += (_, _) => OnUi(() => OnPropertyChanged(nameof(DnsText)));
        controller.FinderProgressChanged += (_, p) => OnUi(() =>
        {
            if (controller.Status.State == ConnectionState.Searching && p.Count > 0)
            {
                Detail = Loc.Format("Home_Searching_Detail", p.Index, p.Count);
            }
        });
        asn.NetworkChanged += (_, _) => _ = RefreshOperatorAsync(force: true);
        Loc.Instance.LanguageChanged += (_, _) => Refresh();
        theme.ThemeChanged += (_, _) => Refresh();
        settings.Changed += (_, _) => OnUi(Refresh);
        Refresh();
        _ = RefreshOperatorAsync(force: false);
    }

    public string ProfileName => "Discord";

    [ObservableProperty] private string? _gameText;

    /// <summary>Set by the composition root: the chosen game action, for the home line.</summary>
    internal Func<string> _settingsAction = () => "SafeMode";

    /// <summary>Error screens link to a help topic; the shell opens the help page there.</summary>
    public event EventHandler<string>? HelpRequested;

    public event EventHandler? OpenDnsSettingsRequested;

    private bool _quarantined;
    private bool _quarantineChecked;

    /// <summary>Engine files missing: ask Defender's history once (read-only) so the message can name it.</summary>
    private void CheckQuarantine(ConnectionStatus s)
    {
        if (_quarantineChecked || s.EngineError?.Kind != EngineErrorKind.IntegrityFailed || DefenderCheck is null) return;
        _quarantineChecked = true;
        _ = Task.Run(() =>
        {
            if (!DefenderCheck()) return;
            OnUi(() =>
            {
                _quarantined = true;
                Refresh();
            });
        });
    }

    /// <summary>Set by the composition root.</summary>
    internal Func<bool>? DefenderCheck { get; set; }

    // ---------- health ----------
    [ObservableProperty] private string? _healthText;
    [ObservableProperty] private bool _healthBroken;

    private void UpdateHealth(ConnectionStatus s)
    {
        var h = s.State == ConnectionState.Connected ? s.Health : null;
        HealthBroken = h?.State == Ferrydpi.Core.Health.HealthState.Broken;
        var time = h?.LastCheck?.ToLocalTime().ToString("HH:mm", System.Globalization.CultureInfo.CurrentCulture);
        HealthText = h?.State switch
        {
            Ferrydpi.Core.Health.HealthState.Healthy => Loc.Format("Home_Health_Ok", time ?? string.Empty),
            Ferrydpi.Core.Health.HealthState.Suspect => Loc.Get("Home_Health_Suspect"),
            Ferrydpi.Core.Health.HealthState.Offline => Loc.Get("Home_Health_Offline"),
            Ferrydpi.Core.Health.HealthState.Broken => Loc.Get("Home_Health_Broken"),
            Ferrydpi.Core.Health.HealthState.Unknown => Loc.Get("Home_Health_Pending"),
            _ => null,
        };
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private Task SearchAgain() => _controller.SearchAsync(fullScan: false);

    /// <summary>"DNS protected: Cloudflare" while DNS protection is on; hidden otherwise.</summary>
    public string? DnsText => _controller.Dns is { State: Ferrydpi.Core.Dns.DnsProtectionState.On } d
        ? Loc.Format("Home_Dns_On", Ferrydpi.Core.Dns.DohProvider.Get(d.ProviderId ?? string.Empty).Name)
        : null;

    /// <summary>Enabled profiles after the primary one, with their state (filled by <see cref="ProfilesViewModel"/>).</summary>
    public System.Collections.ObjectModel.ObservableCollection<ProfileCardViewModel> OtherProfiles { get; } = new();

    internal void SetOtherProfiles(IEnumerable<ProfileCardViewModel> cards)
    {
        var list = cards.ToList();
        foreach (var gone in OtherProfiles.Except(list).ToList()) OtherProfiles.Remove(gone);
        foreach (var c in list.Where(c => !OtherProfiles.Contains(c))) OtherProfiles.Add(c);
    }

    /// <summary>Raised on the UI thread after each operator lookup (null when unknown or disabled).</summary>
    public event EventHandler<AsnInfo?>? OperatorResolved;

    [RelayCommand]
    private async Task Primary()
    {
        switch (_controller.Status.State)
        {
            case ConnectionState.Searching:
                _controller.CancelSearch();
                break;
            case ConnectionState.Connected or ConnectionState.Starting:
                await _controller.StopAsync();
                break;
            default:
                await _controller.StartAsync();
                break;
        }
    }

    [RelayCommand]
    private Task OpenDiscord() => _controller.Status.Proxy is { } proxy ? _actions.OpenDiscordAsync(proxy) : Task.CompletedTask;

    /// <summary>Safe mode on: ByeDPI only. Off: back to automatic (zapret first).</summary>
    [RelayCommand]
    private void ToggleSafeMode() =>
        _controller.SetMode(_controller.Mode == EngineMode.SafeOnly ? EngineMode.Auto : EngineMode.SafeOnly);

    [RelayCommand]
    private Task VoiceWorks() => _controller.ConfirmVoiceAsync(true);

    [RelayCommand]
    private Task VoiceFails() => _controller.ConfirmVoiceAsync(false);

    [RelayCommand]
    private Task StartAnyway() => _controller.StartVoiceOnlyAsync();

    [RelayCommand]
    private async Task RunErrorAction()
    {
        switch (_errorAction)
        {
            case ErrorAction.Retry: await _controller.StartAsync(); break;
            case ErrorAction.Research:
                _controller.ForgetSaved();
                await _controller.SearchAsync(fullScan: false);
                break;
            case ErrorAction.RestartElevated: await _actions.RestartElevatedAsync(); break;
            case ErrorAction.CleanDriver: await _actions.CleanDriverAsync(); break;
            case ErrorAction.Report: await _actions.CreateReportAsync(); break;
            case ErrorAction.RestartApp: AppActions.RestartApp(); break;
            case ErrorAction.OpenHelp: HelpRequested?.Invoke(this, "antivirus"); break;
            case ErrorAction.OpenDnsSettings: OpenDnsSettingsRequested?.Invoke(this, EventArgs.Empty); break;
        }
    }

    /// <summary>Called once the first-run privacy step is done; no external request happens before that.</summary>
    public Task RefreshOperatorAsync() => RefreshOperatorAsync(force: false);

    private async Task RefreshOperatorAsync(bool force)
    {
        if (!_settings.Current.FirstRunCompleted)
        {
            OperatorText = Loc.Get("Home_Operator_Unknown");
            return;
        }

        var info = await _asn.ResolveAsync(force);
        OnUi(() =>
        {
            OperatorText = info is null ? Loc.Get("Home_Operator_Unknown") : Loc.Format("Home_Operator", info.DisplayName);
            OperatorResolved?.Invoke(this, info);
        });
    }

    private void Refresh()
    {
        var s = _controller.Status;
        ShowVoiceQuestion = false;
        ShowStartAnyway = false;
        ShowErrorAction = false;
        DetailIcon = null;
        DetailBrush = Res.Brush("TextSecondary");
        _errorAction = ErrorAction.None;
        IsBusy = s.State is ConnectionState.Searching or ConnectionState.Starting;
        ShowOpenDiscord = s.State == ConnectionState.Connected && s.IsSafeMode && s.Proxy is not null;
        ShowModeToggle = s.State is ConnectionState.Stopped or ConnectionState.Error;
        var safeOnly = _controller.Mode == EngineMode.SafeOnly;
        ModeToggleLabel = Loc.Get(safeOnly ? "Home_Mode_Normal" : "Home_Mode_Safe");
        UpdateHealth(s);
        CheckQuarantine(s);
        GameText = s.GameMode is { } game ? Loc.Format("Home_Game", game, Loc.Get("Home_Game_" + _settingsAction())) : null;
        ModeText = Loc.Format("Home_ModeLine", Loc.Get("Mode_" + _controller.Mode)) + (s.State == ConnectionState.Connected && s.Engine is { } engine ? $" · {EngineName(engine)}" : string.Empty);

        switch (s.State)
        {
            case ConnectionState.Searching:
                Scene = SceneState.Searching;
                Title = Loc.Get("Home_Searching");
                Detail = Loc.Get("Home_Searching_Start");
                PrimaryLabel = Loc.Get("Home_Cancel");
                PrimaryIcon = Res.Icon("Close");
                Messages = new(StatusKind.Unknown, Loc.Get("Status_Messages_Testing"));
                Voice = new(StatusKind.Unknown, Loc.Get("Status_Voice_Waiting"));
                break;

            case ConnectionState.Starting:
                Scene = SceneState.Searching;
                Title = Loc.Get("Home_Starting");
                Detail = string.Empty;
                PrimaryLabel = Loc.Get("Home_Stop");
                PrimaryIcon = Res.Icon("Stop");
                break;

            case ConnectionState.Connected:
                Scene = SceneState.Connected;
                Title = Loc.Get("Home_Connected");
                Detail = s.Partial ? Loc.Get("Home_Partial_Detail") : Loc.Get("Home_Connected_Detail");
                if (s.Partial)
                {
                    DetailIcon = Res.Icon("Alert");
                    DetailBrush = Res.Brush("Warning");
                }

                PrimaryLabel = Loc.Get("Home_Stop");
                PrimaryIcon = Res.Icon("Stop");
                Messages = s.MessagesOk == true
                    ? new(StatusKind.Ok, Loc.Get("Status_Messages_Ok"))
                    : new(StatusKind.Partial, Loc.Get("Status_Messages_Partial"));
                if (s.IsSafeMode)
                {
                    Detail = Loc.Get(s.FellBackFrom is null ? "Home_Connected_Safe_Detail" : "Home_Connected_FellBack_Detail");
                    DetailIcon = Res.Icon("Info");
                    DetailBrush = Res.Brush("Info");
                }

                Voice = s.IsSafeMode ? new(StatusKind.Info, Loc.Get("Status_Voice_SafeMode"))
                    : !s.VoiceAvailable ? new(StatusKind.Unknown, Loc.Get("Status_Voice_Off"))
                    : s.VoiceConfirmed switch
                    {
                        true => new(StatusKind.Ok, Loc.Get("Status_Voice_Ok")),
                        false => new(StatusKind.Fail, Loc.Get("Status_Voice_Fail")),
                        _ => new(StatusKind.Info, Loc.Get("Status_Voice_Unverified")),
                    };
                ShowVoiceQuestion = s.VoiceAvailable && s.VoiceConfirmed is null;
                break;

            case ConnectionState.Error:
                Scene = SceneState.Error;
                Title = Loc.Get("Home_Error");
                PrimaryLabel = Loc.Get("Home_Start");
                PrimaryIcon = Res.Icon("Play");
                Messages = new(StatusKind.Fail, Loc.Get("Status_Messages_Fail"));
                Voice = new(StatusKind.Unknown, Loc.Get("Status_Voice_Off"));
                (Detail, _errorAction) = Explain(s);
                DetailIcon = Res.Icon("Alert");
                DetailBrush = Res.Brush("Error");
                ShowErrorAction = _errorAction != ErrorAction.None;
                ErrorActionLabel = Loc.Get("Action_" + _errorAction);
                SuggestSafeModeOnce(s);
                break;

            default:
                Scene = SceneState.Stopped;
                Title = s.NoBlock ? Loc.Get("Home_NoBlock") : Loc.Get("Home_Stopped");
                Detail = s.NoBlock ? Loc.Get("Home_NoBlock_Detail")
                    : _controller.HasSavedStrategy ? Loc.Get("Home_Stopped_Detail") : Loc.Get("Home_FirstStart_Detail");
                ShowStartAnyway = s.NoBlock && _controller.Mode != EngineMode.SafeOnly; // Voice needs zapret.
                PrimaryLabel = Loc.Get("Home_Start");
                PrimaryIcon = Res.Icon("Play");
                Messages = s.NoBlock ? new(StatusKind.Ok, Loc.Get("Status_Messages_Open")) : new(StatusKind.Unknown, Loc.Get("Status_Messages_Off"));
                Voice = new(StatusKind.Unknown, Loc.Get("Status_Voice_Off"));
                break;
        }
    }

    private static string EngineName(string engineId) => engineId == "byedpi" ? "ByeDPI" : "zapret";

    /// <summary>zapret cannot load its driver or keeps crashing: offer the driver-free mode once per session.</summary>
    private void SuggestSafeModeOnce(ConnectionStatus s)
    {
        if (_safeModeSuggested || s.Engine != "zapret" || _controller.Mode == EngineMode.SafeOnly) return;
        if (s.EngineError?.Kind is not (EngineErrorKind.DriverLoadFailed or EngineErrorKind.AccessDenied or EngineErrorKind.CrashedRepeatedly)) return;
        _safeModeSuggested = true;
        _ = _actions.SuggestSafeModeAsync(s.EngineError.Kind);
    }

    private (string, ErrorAction) Explain(ConnectionStatus s) => s.Problem switch
    {
        ConnectionProblem.StrategyStale => (Loc.Get("Error_Stale"), ErrorAction.Research),
        ConnectionProblem.NothingWorked => (Loc.Get("Error_NothingWorked"), ErrorAction.Report),
        ConnectionProblem.DnsPoisoned => (Loc.Get("Error_DnsPoisoned"), ErrorAction.OpenDnsSettings),
        ConnectionProblem.ServiceUnavailable => (Loc.Get("Error_Service"), ErrorAction.RestartApp),
        _ => s.EngineError?.Kind switch
        {
            EngineErrorKind.NotElevated => (Loc.Get("Error_NotElevated"), ErrorAction.RestartElevated),
            EngineErrorKind.IntegrityFailed => (Loc.Get(_quarantined ? "Error_Quarantined" : "Error_Integrity"), ErrorAction.OpenHelp),
            EngineErrorKind.ConflictDetected => (Loc.Format("Error_Conflict", s.EngineError.Detail), ErrorAction.Retry),
            EngineErrorKind.DriverLoadFailed or EngineErrorKind.AccessDenied => (Loc.Get("Error_Driver"), ErrorAction.CleanDriver),
            EngineErrorKind.CrashedRepeatedly => (Loc.Get("Error_Crashed"), ErrorAction.Retry),
            EngineErrorKind.PortUnavailable => (Loc.Get("Error_Port"), ErrorAction.Retry),
            _ => (Loc.Get("Error_Engine"), ErrorAction.Report),
        },
    };

    internal static void OnUi(Action action)
    {
        var d = Application.Current?.Dispatcher;
        if (d is null || d.CheckAccess()) action();
        else d.BeginInvoke(action);
    }
}

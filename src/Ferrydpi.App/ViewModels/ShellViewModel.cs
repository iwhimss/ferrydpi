using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ferrydpi.App.Services;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Strategies;

namespace Ferrydpi.App.ViewModels;

public sealed partial class AboutViewModel : ObservableObject
{
    private readonly StrategyCatalog _catalog;
    private readonly Services.UpdateCoordinator _updates;
    private bool _later;

    public AboutViewModel(StrategyCatalog catalog, Services.UpdateCoordinator updates)
    {
        _catalog = catalog;
        _updates = updates;
        catalog.Changed += (_, _) => HomeViewModel.OnUi(() => OnPropertyChanged(nameof(StrategyList)));
        updates.Changed += (_, _) => HomeViewModel.OnUi(RaiseUpdate);
        updates.Checker.Changed += (_, _) => HomeViewModel.OnUi(RaiseUpdate);
    }

    private Ferrydpi.Core.Updates.UpdateCheckResult? Result => _updates.Checker.LastResult;

    private Ferrydpi.Core.Updates.UpdateManifest? Offered =>
        Result is { Outcome: Ferrydpi.Core.Updates.UpdateCheckOutcome.Available, Manifest: { } m } ? m : null;

    public bool HasUpdate => Offered is not null && !_later;

    public bool CanInstall => HasUpdate && Result is { ManualOnly: false } && _updates.Phase is Services.UpdatePhase.Idle or Services.UpdatePhase.Failed;

    public bool IsManualOnly => HasUpdate && Result is { ManualOnly: true };

    public bool IsBusy => _updates.Checker.IsChecking || _updates.Phase is Services.UpdatePhase.Downloading or Services.UpdatePhase.Installing;

    public string UpdateTitle => Offered is { } m ? Localization.Loc.Format("Update_Available", m.Version) : Localization.Loc.Get("Update_Title");

    public string UpdateNotes
    {
        get
        {
            if (Offered is not { } m) return string.Empty;
            var lang = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr" : "en";
            return m.Notes.TryGetValue(lang, out var n) && !string.IsNullOrWhiteSpace(n) ? n : m.Notes.Values.FirstOrDefault() ?? string.Empty;
        }
    }

    public string UpdateStatus
    {
        get
        {
            switch (_updates.Phase)
            {
                case Services.UpdatePhase.Downloading:
                    return Localization.Loc.Format("Update_Downloading", (int)Math.Round(_updates.Progress * 100));
                case Services.UpdatePhase.Installing:
                    return Localization.Loc.Get("Update_Installing");
                case Services.UpdatePhase.Failed when _updates.ErrorKey is { } key:
                    return Localization.Loc.Get(key);
            }

            if (_updates.Checker.IsChecking) return Localization.Loc.Get("Update_Checking");
            if (IsManualOnly) return Localization.Loc.Get("Update_ManualOnly");
            if (HasUpdate) return Localization.Loc.Get(_updates.AssetKind == Ferrydpi.Core.Updates.UpdateAssetKind.Portable ? "Update_Ready_Portable" : "Update_Ready_Installer");
            var last = _updates.Checker.LastChecked;
            var lastText = last is null ? string.Empty : " " + Localization.Loc.Format("Update_LastChecked", last.Value.LocalDateTime.ToString("g", System.Globalization.CultureInfo.CurrentCulture));
            return Result?.Outcome switch
            {
                Ferrydpi.Core.Updates.UpdateCheckOutcome.Disabled => Localization.Loc.Get("Update_Disabled"),
                Ferrydpi.Core.Updates.UpdateCheckOutcome.Unreachable => Localization.Loc.Get("Update_Unreachable") + lastText,
                Ferrydpi.Core.Updates.UpdateCheckOutcome.Rejected => Localization.Loc.Get("Update_Rejected"),
                Ferrydpi.Core.Updates.UpdateCheckOutcome.UpToDate or Ferrydpi.Core.Updates.UpdateCheckOutcome.Available => Localization.Loc.Get("Update_UpToDate") + lastText,
                _ => Localization.Loc.Get("Update_NotChecked") + lastText,
            };
        }
    }

    private void RaiseUpdate()
    {
        foreach (var name in new[] { nameof(HasUpdate), nameof(CanInstall), nameof(IsManualOnly), nameof(IsBusy), nameof(UpdateTitle), nameof(UpdateNotes), nameof(UpdateStatus) })
        {
            OnPropertyChanged(name);
        }
    }

    [RelayCommand]
    private async Task CheckUpdates()
    {
        _later = false;
        await _updates.Checker.CheckAsync(manual: true);
    }

    [RelayCommand]
    private Task InstallUpdate() => Offered is { } m ? _updates.InstallAsync(m) : Task.CompletedTask;

    [RelayCommand]
    private void SkipUpdate()
    {
        if (Offered is { } m) _updates.Skip(m);
    }

    [RelayCommand]
    private void LaterUpdate()
    {
        _later = true;
        RaiseUpdate();
    }

    [RelayCommand]
    private void OpenReleasePage() => AppActions.OpenUrl(Offered is { } m ? $"{AppActions.RepositoryUrl}/releases/tag/v{m.Version}" : $"{AppActions.RepositoryUrl}/releases");

    public string Version => AppActions.Version;

    /// <summary>"v2 (built-in)" or "v5 (raw.githubusercontent.com)".</summary>
    public string StrategyList => Localization.Loc.Format("About_StrategyList", _catalog.ListVersion,
        _catalog.Source == "built-in" ? Localization.Loc.Get("About_StrategyList_BuiltIn") : _catalog.Source);

    public string License { get; } = Embedded("Ferrydpi.App.LICENSE.txt");

    public string Notices { get; } = Embedded("Ferrydpi.App.THIRD_PARTY_NOTICES.md");

    [ObservableProperty] private bool _showLicense;

    [RelayCommand]
    private static void OpenGitHub() => AppActions.OpenUrl(AppActions.RepositoryUrl);

    [RelayCommand]
    private void ToggleLicense() => ShowLicense = !ShowLicense;

    private static string Embedded(string name)
    {
        using var stream = typeof(AboutViewModel).Assembly.GetManifestResourceStream(name);
        if (stream is null) return string.Empty;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

public sealed partial class FirstRunViewModel : ObservableObject
{
    private readonly SettingsStore _settings;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStep1), nameof(IsStep2), nameof(IsStep3), nameof(IsLast), nameof(CanGoBack), nameof(StepText))]
    private int _step;

    public FirstRunViewModel(SettingsStore settings)
    {
        _settings = settings;
    }

    public event EventHandler<bool>? Finished;

    public bool IsStep1 => Step == 0;

    public bool IsStep2 => Step == 1;

    public bool IsStep3 => Step == 2;

    public bool IsLast => Step == 2;

    public bool CanGoBack => Step > 0;

    public string StepText => $"{Step + 1} / 3";

    public bool AllowAsnLookup
    {
        get => _settings.Current.AllowAsnLookup;
        set
        {
            _settings.Update(s => s.AllowAsnLookup = value);
            OnPropertyChanged();
        }
    }

    public bool AllowStrategyUpdates
    {
        get => _settings.Current.AllowStrategyUpdates;
        set
        {
            _settings.Update(s => s.AllowStrategyUpdates = value);
            OnPropertyChanged();
        }
    }

    [RelayCommand]
    private void Next()
    {
        if (Step < 2) Step++;
    }

    [RelayCommand]
    private void Back()
    {
        if (Step > 0) Step--;
    }

    [RelayCommand]
    private void Finish(string? search)
    {
        _settings.Update(s => s.FirstRunCompleted = true);
        Finished?.Invoke(this, search == "search");
    }
}

public enum Page { Home, Profiles, Finder, Logs, Settings, Help, About }

public sealed partial class ShellViewModel : ObservableObject
{
    private readonly object[] _pages;

    [ObservableProperty] private object _currentPage;
    [ObservableProperty] private int _direction = 1;
    [ObservableProperty] private bool _showFirstRun;

    public ShellViewModel(
        HomeViewModel home,
        ProfilesViewModel profiles,
        FinderViewModel finder,
        LogsViewModel logs,
        SettingsViewModel settings,
        HelpViewModel help,
        AboutViewModel about,
        FirstRunViewModel firstRun,
        DialogService dialogs,
        SettingsStore store,
        IConnection controller)
    {
        _pages = [home, profiles, finder, logs, settings, help, about];
        Help = help;
        About = about;
        about.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AboutViewModel.HasUpdate)) OnPropertyChanged(nameof(ShowUpdateBanner));
        };
        home.HelpRequested += (_, topic) => OpenHelp(topic);
        home.OpenDnsSettingsRequested += (_, _) => Navigate(Page.Settings);
        Profiles = profiles;
        home._settingsAction = () => store.Current.GameAction.ToString();
        finder.OpenDnsSettingsRequested += (_, _) => Navigate(Page.Settings);
        void SyncHome() => home.SetOtherProfiles(profiles.Cards.Where(c => c.IsEnabled && c.Id != controller.PrimaryProfileId));
        profiles.Changed += (_, _) => SyncHome();
        SyncHome();
        _currentPage = home;
        Home = home;
        FirstRun = firstRun;
        Dialogs = dialogs;
        ShowFirstRun = !store.Current.FirstRunCompleted;
        firstRun.Finished += async (_, search) =>
        {
            ShowFirstRun = false;
            Navigate(Page.Home);
            _ = home.RefreshOperatorAsync();
            if (search) await controller.StartAsync();
        };
    }

    public HomeViewModel Home { get; }

    public ProfilesViewModel Profiles { get; }

    public FirstRunViewModel FirstRun { get; }

    public DialogService Dialogs { get; }

    public Page Current { get; private set; } = Page.Home;

    public bool IsHome { get => Current == Page.Home; set { if (value) Navigate(Page.Home); } }

    public bool IsProfiles { get => Current == Page.Profiles; set { if (value) Navigate(Page.Profiles); } }

    public bool IsFinder { get => Current == Page.Finder; set { if (value) Navigate(Page.Finder); } }

    public bool IsLogs { get => Current == Page.Logs; set { if (value) Navigate(Page.Logs); } }

    public bool IsSettings { get => Current == Page.Settings; set { if (value) Navigate(Page.Settings); } }

    public bool IsAbout { get => Current == Page.About; set { if (value) Navigate(Page.About); } }

    public bool IsHelp { get => Current == Page.Help; set { if (value) Navigate(Page.Help); } }

    public HelpViewModel Help { get; }

    public AboutViewModel About { get; }

    /// <summary>The update notice above every page except About, which shows the full update card itself.</summary>
    public bool ShowUpdateBanner => About.HasUpdate && Current != Page.About && !ShowFirstRun;

    [RelayCommand]
    private void OpenUpdate() => Navigate(Page.About);

    partial void OnShowFirstRunChanged(bool value) => OnPropertyChanged(nameof(ShowUpdateBanner));

    /// <summary>Deep link from an error screen to one FAQ topic.</summary>
    public void OpenHelp(string topicId)
    {
        Navigate(Page.Help);
        Help.Open(topicId);
    }

    public void Navigate(Page page)
    {
        if (page == Current) return;
        Direction = page > Current ? 1 : -1;
        Current = page;
        CurrentPage = _pages[(int)page];
        OnPropertyChanged(nameof(Current));
        OnPropertyChanged(nameof(ShowUpdateBanner));
        OnPropertyChanged(nameof(IsHome));
        OnPropertyChanged(nameof(IsProfiles));
        OnPropertyChanged(nameof(IsFinder));
        OnPropertyChanged(nameof(IsLogs));
        OnPropertyChanged(nameof(IsSettings));
        OnPropertyChanged(nameof(IsAbout));
        OnPropertyChanged(nameof(IsHelp));
    }
}

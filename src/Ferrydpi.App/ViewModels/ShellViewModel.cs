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

    public AboutViewModel(StrategyCatalog catalog)
    {
        _catalog = catalog;
        catalog.Changed += (_, _) => HomeViewModel.OnUi(() => OnPropertyChanged(nameof(StrategyList)));
    }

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

public enum Page { Home, Finder, Logs, Settings, About }

public sealed partial class ShellViewModel : ObservableObject
{
    private readonly object[] _pages;

    [ObservableProperty] private object _currentPage;
    [ObservableProperty] private int _direction = 1;
    [ObservableProperty] private bool _showFirstRun;

    public ShellViewModel(
        HomeViewModel home,
        FinderViewModel finder,
        LogsViewModel logs,
        SettingsViewModel settings,
        AboutViewModel about,
        FirstRunViewModel firstRun,
        DialogService dialogs,
        SettingsStore store,
        ConnectionController controller)
    {
        _pages = [home, finder, logs, settings, about];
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

    public FirstRunViewModel FirstRun { get; }

    public DialogService Dialogs { get; }

    public Page Current { get; private set; } = Page.Home;

    public bool IsHome { get => Current == Page.Home; set { if (value) Navigate(Page.Home); } }

    public bool IsFinder { get => Current == Page.Finder; set { if (value) Navigate(Page.Finder); } }

    public bool IsLogs { get => Current == Page.Logs; set { if (value) Navigate(Page.Logs); } }

    public bool IsSettings { get => Current == Page.Settings; set { if (value) Navigate(Page.Settings); } }

    public bool IsAbout { get => Current == Page.About; set { if (value) Navigate(Page.About); } }

    public void Navigate(Page page)
    {
        if (page == Current) return;
        Direction = page > Current ? 1 : -1;
        Current = page;
        CurrentPage = _pages[(int)page];
        OnPropertyChanged(nameof(Current));
        OnPropertyChanged(nameof(IsHome));
        OnPropertyChanged(nameof(IsFinder));
        OnPropertyChanged(nameof(IsLogs));
        OnPropertyChanged(nameof(IsSettings));
        OnPropertyChanged(nameof(IsAbout));
    }
}

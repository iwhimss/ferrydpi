using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ferrydpi.App.Localization;
using Ferrydpi.App.Services;
using Ferrydpi.Core.Localization;
using Ferrydpi.Core.Paths;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Changes;

namespace Ferrydpi.App.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsStore _settings;
    private readonly ThemeManager _theme;
    private readonly AppActions _actions;
    private readonly AppPaths _paths;

    private readonly IConnection _controller;
    private readonly ChangeLedger _ledger;

    public SettingsViewModel(SettingsStore settings, ThemeManager theme, AppActions actions, AppPaths paths, IConnection controller, ChangeLedger ledger)
    {
        _settings = settings;
        _theme = theme;
        _actions = actions;
        _paths = paths;
        _controller = controller;
        _ledger = ledger;
        ledger.Changed += (_, _) => HomeViewModel.OnUi(RefreshChanges);
        RefreshChanges();
        controller.StatusChanged += (_, _) => HomeViewModel.OnUi(() => OnPropertyChanged(nameof(ProxyAddress)));
        settings.Changed += (_, _) => HomeViewModel.OnUi(() =>
        {
            OnPropertyChanged(nameof(ModeAuto));
            OnPropertyChanged(nameof(ModeSafeFirst));
            OnPropertyChanged(nameof(ModeSafeOnly));
        });
    }

    public bool ModeAuto { get => S.EngineMode == EngineMode.Auto; set { if (value) _controller.SetMode(EngineMode.Auto); } }

    public bool ModeSafeFirst { get => S.EngineMode == EngineMode.SafeFirst; set { if (value) _controller.SetMode(EngineMode.SafeFirst); } }

    public bool ModeSafeOnly { get => S.EngineMode == EngineMode.SafeOnly; set { if (value) _controller.SetMode(EngineMode.SafeOnly); } }

    /// <summary>"127.0.0.1:1080" while safe mode runs; browsers can use it as a SOCKS5 proxy.</summary>
    public string? ProxyAddress => _controller.Status is { State: ConnectionState.Connected, Proxy: { } p } ? p.ToString() : null;

    [RelayCommand]
    private void CopyProxy()
    {
        if (ProxyAddress is { } address) System.Windows.Clipboard.SetText("socks5://" + address);
    }

    private AppSettings S => _settings.Current;

    // Language: null = follow Windows.
    public bool LangSystem { get => S.Language is null; set { if (value) SetLanguage(null); } }

    public bool LangTr { get => S.Language == "tr"; set { if (value) SetLanguage("tr"); } }

    public bool LangEn { get => S.Language == "en"; set { if (value) SetLanguage("en"); } }

    public bool ThemeSystem { get => S.Theme == ThemePreference.System; set { if (value) SetTheme(ThemePreference.System); } }

    public bool ThemeLight { get => S.Theme == ThemePreference.Light; set { if (value) SetTheme(ThemePreference.Light); } }

    public bool ThemeDark { get => S.Theme == ThemePreference.Dark; set { if (value) SetTheme(ThemePreference.Dark); } }

    public bool CloseToTray { get => S.CloseBehavior == CloseBehavior.MinimizeToTray; set { if (value) SetClose(CloseBehavior.MinimizeToTray); } }

    public bool CloseExits { get => S.CloseBehavior == CloseBehavior.Exit; set { if (value) SetClose(CloseBehavior.Exit); } }

    public bool ShowNotifications
    {
        get => S.ShowNotifications;
        set
        {
            _settings.Update(s => s.ShowNotifications = value);
            OnPropertyChanged();
        }
    }

    public bool AllowStrategyUpdates
    {
        get => S.AllowStrategyUpdates;
        set
        {
            _settings.Update(s => s.AllowStrategyUpdates = value);
            OnPropertyChanged();
        }
    }

    public bool AllowUpdateCheck
    {
        get => S.AllowUpdateCheck;
        set
        {
            _settings.Update(s => s.AllowUpdateCheck = value);
            OnPropertyChanged();
        }
    }

    /// <summary>Every 0.x release is a pre-release, so the switch is on and locked until 1.0.</summary>
    public bool BetaLocked => AppActions.Version.StartsWith("0.", StringComparison.Ordinal);

    public bool CanChangeBeta => !BetaLocked;

    public bool IncludeBetaUpdates
    {
        get => BetaLocked || S.IncludeBetaUpdates;
        set
        {
            _settings.Update(s => s.IncludeBetaUpdates = value);
            OnPropertyChanged();
        }
    }

    public bool AllowAsnLookup
    {
        get => S.AllowAsnLookup;
        set
        {
            _settings.Update(s => s.AllowAsnLookup = value);
            OnPropertyChanged();
        }
    }

    public string DataDirectory => _paths.DataDirectory;

    /// <summary>"Changes Ferrydpi made to this computer", newest first.</summary>
    public System.Collections.ObjectModel.ObservableCollection<string> Changes { get; } = new();

    public bool HasChanges => Changes.Count > 0;

    private void RefreshChanges()
    {
        Changes.Clear();
        foreach (var e in _ledger.Entries.Reverse()) Changes.Add(AppActions.Describe(e));
        OnPropertyChanged(nameof(HasChanges));
    }

    // Startup. Real state is read from Windows (service list, Task Scheduler), not from settings.
    private bool _serviceInstalled = ServiceChange.IsInstalled();
    private bool _taskInstalled = ScheduledTaskChange.IsInstalled();

    public bool CanInstallService => _actions.CanInstallService || _serviceInstalled;

    public bool RunAsService
    {
        get => _serviceInstalled;
        set
        {
            if (value == _serviceInstalled) return;
            _ = ToggleAsync(() => _actions.SetServiceAsync(value), () => _serviceInstalled = ServiceChange.IsInstalled(), nameof(RunAsService));
        }
    }

    public bool StartAtSignIn
    {
        get => _taskInstalled;
        set
        {
            if (value == _taskInstalled) return;
            _ = ToggleAsync(() => _actions.SetLogonTaskAsync(value), () => _taskInstalled = ScheduledTaskChange.IsInstalled(), nameof(StartAtSignIn));
        }
    }

    private async Task ToggleAsync(Func<Task<bool>> change, Action reread, string property)
    {
        await change();
        await Task.Run(reread);
        OnPropertyChanged(property);
    }

    public bool IsPortable => _actions.IsPortable;

    [RelayCommand]
    private Task Repair() => _actions.RepairAsync();

    [RelayCommand]
    private Task CleanupSystem() => _actions.CleanupSystemAsync();

    [RelayCommand]
    private Task RevertAll() => _actions.RevertAllChangesAsync();

    [RelayCommand]
    private Task CleanDriver() => _actions.CleanDriverAsync();

    [RelayCommand]
    private Task CreateReport() => _actions.CreateReportAsync();

    [RelayCommand]
    private void OpenDataFolder() => AppActions.OpenFolder(_paths.DataDirectory);

    private void SetLanguage(string? code)
    {
        _settings.Update(s => s.Language = code);
        Loc.Instance.SetLanguage(CultureSelector.Resolve(code));
        OnPropertyChanged(string.Empty);
    }

    private void SetTheme(ThemePreference theme)
    {
        _settings.Update(s => s.Theme = theme);
        _theme.Apply();
        OnPropertyChanged(string.Empty);
    }

    private void SetClose(CloseBehavior behavior)
    {
        _settings.Update(s => s.CloseBehavior = behavior);
        OnPropertyChanged(string.Empty);
    }
}

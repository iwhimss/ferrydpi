using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ferrydpi.App.Localization;
using Ferrydpi.App.Services;
using Ferrydpi.Core.Localization;
using Ferrydpi.Core.Paths;
using Ferrydpi.Core.Settings;

namespace Ferrydpi.App.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsStore _settings;
    private readonly ThemeManager _theme;
    private readonly AppActions _actions;
    private readonly AppPaths _paths;

    public SettingsViewModel(SettingsStore settings, ThemeManager theme, AppActions actions, AppPaths paths)
    {
        _settings = settings;
        _theme = theme;
        _actions = actions;
        _paths = paths;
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

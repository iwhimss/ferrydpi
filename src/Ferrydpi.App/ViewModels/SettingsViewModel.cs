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

    public SettingsViewModel(SettingsStore settings, ThemeManager theme, AppActions actions, AppPaths paths, IConnection controller, ChangeLedger ledger,
        DialogService dialogs)
    {
        _dialogs = dialogs;
        DnsProviders = Ferrydpi.Core.Dns.DohProvider.All.Select(p => new DnsProviderOption(this, p.Id, p.Name)).ToList();
        controller.StatusChanged += (_, _) => HomeViewModel.OnUi(RefreshDns);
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

    // ---------- game compatibility ----------
    public bool GameCompatEnabled
    {
        get => S.GameCompatEnabled;
        set
        {
            _settings.Update(s => s.GameCompatEnabled = value);
            OnPropertyChanged();
        }
    }

    public bool GameSafe { get => S.GameAction == Ferrydpi.Core.GameCompat.GameAction.SafeMode; set { if (value) SetGameAction(Ferrydpi.Core.GameCompat.GameAction.SafeMode); } }

    public bool GameStop { get => S.GameAction == Ferrydpi.Core.GameCompat.GameAction.StopEngine; set { if (value) SetGameAction(Ferrydpi.Core.GameCompat.GameAction.StopEngine); } }

    public bool GameWarn { get => S.GameAction == Ferrydpi.Core.GameCompat.GameAction.WarnOnly; set { if (value) SetGameAction(Ferrydpi.Core.GameCompat.GameAction.WarnOnly); } }

    private void SetGameAction(Ferrydpi.Core.GameCompat.GameAction action)
    {
        _settings.Update(s => s.GameAction = action);
        OnPropertyChanged(nameof(GameSafe));
        OnPropertyChanged(nameof(GameStop));
        OnPropertyChanged(nameof(GameWarn));
    }

    /// <summary>One process name per line; saved normalized ("Game.exe" → "game") when the box loses focus.</summary>
    public string CustomGames
    {
        get => string.Join(Environment.NewLine, S.CustomGameProcesses);
        set
        {
            var lines = value.Split(['\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var names = lines.Select(Ferrydpi.Core.GameCompat.AntiCheatCatalog.NormalizeProcessName).Where(n => n is not null).Distinct().Take(50).ToList();
            CustomGamesError = names.Count < lines.Length ? Loc.Get("Settings_Game_Custom_Invalid") : null;
            _settings.Update(s => s.CustomGameProcesses = names!);
            OnPropertyChanged();
            OnPropertyChanged(nameof(CustomGamesError));
        }
    }

    public string? CustomGamesError { get; private set; }

    /// <summary>Boot-time anti-cheat drivers (Vanguard): suggest safe-first mode up front.</summary>
    public string? BootDriverNote { get; } = Ferrydpi.Core.GameCompat.AntiCheatCatalog.InstalledBootDrivers() is { Count: > 0 } d
        ? Loc.Format("Settings_Game_BootDriver", string.Join(", ", d.Select(a => a.Name)))
        : null;

    public bool Health5 { get => S.HealthCheckMinutes == 5; set { if (value) SetHealth(5); } }

    public bool Health10 { get => S.HealthCheckMinutes == 10; set { if (value) SetHealth(10); } }

    public bool Health30 { get => S.HealthCheckMinutes == 30; set { if (value) SetHealth(30); } }

    public bool HealthOff { get => S.HealthCheckMinutes <= 0; set { if (value) SetHealth(0); } }

    private void SetHealth(int minutes)
    {
        _settings.Update(s => s.HealthCheckMinutes = minutes);
        OnPropertyChanged(nameof(Health5));
        OnPropertyChanged(nameof(Health10));
        OnPropertyChanged(nameof(Health30));
        OnPropertyChanged(nameof(HealthOff));
    }

    // ---------- DNS protection ----------
    private readonly DialogService _dialogs;
    private bool _dnsBusy;

    public IReadOnlyList<DnsProviderOption> DnsProviders { get; }

    public bool DnsEnabled
    {
        get => _controller.Dns.State == Ferrydpi.Core.Dns.DnsProtectionState.On;
        set
        {
            if (value != DnsEnabled) _ = SetDnsAsync(value, S.DnsProvider);
        }
    }

    public bool DnsBusy
    {
        get => _dnsBusy;
        private set
        {
            _dnsBusy = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DnsStatusText));
            RestoreDnsCommand.NotifyCanExecuteChanged();
        }
    }

    public string DnsStatusText
    {
        get
        {
            if (DnsBusy) return Loc.Get("Settings_Dns_Working");
            var d = _controller.Dns;
            var name = Ferrydpi.Core.Dns.DohProvider.Get(d.ProviderId ?? S.DnsProvider).Name;
            return d switch
            {
                { State: Ferrydpi.Core.Dns.DnsProtectionState.On } => Loc.Format("Settings_Dns_On", name),
                { Error: Ferrydpi.Core.Dns.DnsProtectionError.PortInUse } => Loc.Get("Settings_Dns_PortInUse"),
                { Error: Ferrydpi.Core.Dns.DnsProtectionError.RestoreFailed } or { PendingRestore: true } => Loc.Get("Settings_Dns_RestoreFailed"),
                { Error: Ferrydpi.Core.Dns.DnsProtectionError.ApplyFailed } => Loc.Get("Settings_Dns_ApplyFailed"),
                _ => Loc.Get("Settings_Dns_Off"),
            };
        }
    }

    public bool DnsHasProblem => _controller.Dns.State == Ferrydpi.Core.Dns.DnsProtectionState.Failed;

    public bool AdvancedMode
    {
        get => S.AdvancedMode;
        set
        {
            _settings.Update(s => s.AdvancedMode = value);
            OnPropertyChanged();
        }
    }

    public bool DnsCheckWithDoh
    {
        get => S.DnsCheckWithDoh;
        set
        {
            _settings.Update(s => s.DnsCheckWithDoh = value);
            OnPropertyChanged();
        }
    }

    internal async Task SelectProviderAsync(string id)
    {
        if (id == S.DnsProvider) return;
        if (DnsEnabled) await SetDnsAsync(true, id, confirmed: true);
        else _settings.Update(s => s.DnsProvider = id);
        foreach (var p in DnsProviders) p.Refresh();
    }

    internal string SelectedProvider => S.DnsProvider;

    private bool CanRestoreDns() => !DnsBusy && (_controller.Dns.State != Ferrydpi.Core.Dns.DnsProtectionState.Off || _controller.Dns.PendingRestore);

    [RelayCommand(CanExecute = nameof(CanRestoreDns))]
    private Task RestoreDns() => SetDnsAsync(false, S.DnsProvider);

    /// <summary>Turning on changes the DNS of every network adapter: always asked first (backed up, undone when turned off).</summary>
    private async Task SetDnsAsync(bool enabled, string providerId, bool confirmed = false)
    {
        if (enabled && !confirmed)
        {
            var ok = await _dialogs.ShowAsync(new DialogRequest
            {
                Title = Loc.Get("Settings_Dns_Confirm_Title"),
                Body = Loc.Format("Settings_Dns_Confirm_Body", Ferrydpi.Core.Dns.DohProvider.Get(providerId).Name),
                ConfirmText = Loc.Get("Settings_Dns_Confirm"),
                CancelText = Loc.Get("Common_Cancel"),
            });
            if (!ok)
            {
                OnPropertyChanged(nameof(DnsEnabled));
                return;
            }
        }

        DnsBusy = true;
        try
        {
            await _controller.SetDnsProtectionAsync(enabled, providerId);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or InvalidOperationException)
        {
            await _dialogs.ShowAsync(new DialogRequest { Title = Loc.Get("Settings_Dns_ApplyFailed"), Body = ex.Message, ConfirmText = Loc.Get("Common_Ok") });
        }
        finally
        {
            DnsBusy = false;
            RefreshDns();
        }
    }

    private void RefreshDns()
    {
        OnPropertyChanged(nameof(DnsEnabled));
        OnPropertyChanged(nameof(DnsStatusText));
        OnPropertyChanged(nameof(DnsHasProblem));
        RestoreDnsCommand.NotifyCanExecuteChanged();
        foreach (var p in DnsProviders) p.Refresh();
    }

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

/// <summary>One DoH provider chip in Settings.</summary>
public sealed class DnsProviderOption(SettingsViewModel owner, string id, string name) : ObservableObject
{
    public string Id { get; } = id;

    public string Name { get; } = name;

    public bool IsSelected
    {
        get => owner.SelectedProvider == Id;
        set
        {
            if (value) _ = owner.SelectProviderAsync(Id);
        }
    }

    internal void Refresh() => OnPropertyChanged(nameof(IsSelected));
}

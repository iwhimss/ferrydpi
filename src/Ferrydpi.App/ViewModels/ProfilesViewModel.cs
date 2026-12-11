using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ferrydpi.App.Localization;
using Ferrydpi.App.Services;
using Ferrydpi.Core.Control;
using Ferrydpi.Core.Engines.Zapret;
using Ferrydpi.Core.Profiles;
using Ferrydpi.Core.Settings;
using Ferrydpi.Core.Strategies;
using Microsoft.Extensions.Logging;

namespace Ferrydpi.App.ViewModels;

/// <summary>One profile on the Profiles page (and in the tray menu).</summary>
public sealed partial class ProfileCardViewModel(ProfilesViewModel owner, Profile profile) : ObservableObject
{
    public Profile Profile { get; private set; } = profile;

    public string Id => Profile.Id;

    public string Name => Profile.Name.For(Loc.Instance.LanguageCode);

    public bool IsCustom => !Profile.BuiltIn;

    public string Summary => Profile.Ipsets.Count > 0
        ? Loc.Format("Profiles_Summary_Ip", Profile.Hosts.Count, Profile.Ipsets.Count)
        : Loc.Format("Profiles_Summary", Profile.Hosts.Count);

    public bool IsEnabled
    {
        get => owner.IsEnabled(Id);
        set => _ = owner.SetEnabledAsync(this, value);
    }

    [ObservableProperty] private StatusItem _badge = new(StatusKind.Unknown, string.Empty);
    [ObservableProperty] private string _strategyText = string.Empty;
    [ObservableProperty] private string? _conflictText;
    [ObservableProperty] private bool _isRemoving;

    internal void Refresh(Profile profile)
    {
        Profile = profile;
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(IsEnabled));
    }

    [RelayCommand]
    private Task Search() => owner.SearchAsync(this);

    [RelayCommand]
    private void Edit() => owner.OpenEditor(this);

    [RelayCommand]
    private void Export() => owner.Export(this);

    [RelayCommand]
    private Task Delete() => owner.DeleteAsync(this);
}

/// <summary>Profiles page: turn services on and off, find their strategies, make and share custom lists.</summary>
public sealed partial class ProfilesViewModel : ObservableObject
{
    private readonly ProfileStore _store;
    private readonly SettingsStore _settings;
    private readonly IConnection _connection;
    private readonly StrategyCatalog _catalog;
    private readonly DialogService _dialogs;
    private readonly ILogger<ProfilesViewModel> _logger;
    private string? _editingId;

    public ProfilesViewModel(ProfileStore store, SettingsStore settings, IConnection connection, StrategyCatalog catalog, DialogService dialogs,
        ILogger<ProfilesViewModel> logger)
    {
        _store = store;
        _settings = settings;
        _connection = connection;
        _catalog = catalog;
        _dialogs = dialogs;
        _logger = logger;
        Rebuild();
        store.Changed += (_, _) => HomeViewModel.OnUi(Rebuild);
        settings.Changed += (_, _) => HomeViewModel.OnUi(RefreshStates);
        connection.StatusChanged += (_, _) => HomeViewModel.OnUi(RefreshStates);
    }

    public ObservableCollection<ProfileCardViewModel> Cards { get; } = new();

    /// <summary>Raised when the cards or their state change (tray menu, home page).</summary>
    public event EventHandler? Changed;

    public bool IsBusy => _connection.IsSearching;

    // Editor
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsList))] private bool _isEditing;
    [ObservableProperty] private string _editTitle = string.Empty;
    [ObservableProperty] private string _editName = string.Empty;
    [ObservableProperty] private string _editHosts = string.Empty;
    [ObservableProperty] private string _editIpsets = string.Empty;
    [ObservableProperty] private string _editSummary = string.Empty;
    [ObservableProperty] private bool _canSave;

    public ObservableCollection<string> EditErrors { get; } = new();

    public bool IsList => !IsEditing;

    internal bool IsEnabled(string id) => _settings.Current.EnabledProfiles.Contains(id, StringComparer.Ordinal);

    internal async Task SetEnabledAsync(ProfileCardViewModel card, bool on)
    {
        if (on == IsEnabled(card.Id)) return;
        _settings.Update(s =>
        {
            s.EnabledProfiles.Remove(card.Id);
            if (on) s.EnabledProfiles.Add(card.Id);
        });
        card.Refresh(card.Profile);
        await _connection.ApplyProfilesAsync();
        // Turned on without a strategy yet: find one right away (it runs next to the others).
        if (on && !_settings.Current.SelectedStrategies.ContainsKey(card.Id) && !_connection.IsSearching) await _connection.SearchProfileAsync(card.Id, fullScan: false);
    }

    internal Task SearchAsync(ProfileCardViewModel card) =>
        _connection.IsSearching ? Task.CompletedTask : _connection.SearchProfileAsync(card.Id, fullScan: false);

    [RelayCommand]
    private Task SearchAll() => _connection.IsSearching ? Task.CompletedTask : _connection.SearchAllAsync(fullScan: false);

    [RelayCommand]
    private void NewProfile()
    {
        _editingId = null;
        EditTitle = Loc.Get("Profiles_New");
        EditName = string.Empty;
        EditHosts = string.Empty;
        EditIpsets = string.Empty;
        IsEditing = true;
    }

    internal void OpenEditor(ProfileCardViewModel card)
    {
        if (!card.IsCustom) return;
        _editingId = card.Id;
        EditTitle = Loc.Format("Profiles_Edit_Title", card.Name);
        EditName = card.Name;
        EditHosts = string.Join(Environment.NewLine, card.Profile.Hosts);
        EditIpsets = string.Join(Environment.NewLine, card.Profile.Ipsets);
        IsEditing = true;
    }

    partial void OnEditNameChanged(string value) => Validate();

    partial void OnEditHostsChanged(string value) => Validate();

    partial void OnEditIpsetsChanged(string value) => Validate();

    private (EntryCheck Hosts, EntryCheck Ipsets) Validate()
    {
        var hosts = EntryValidator.Hosts(EditHosts);
        var ipsets = EntryValidator.Cidrs(EditIpsets);
        EditErrors.Clear();
        foreach (var e in hosts.Errors) EditErrors.Add(Loc.Format("Profiles_Error_Host", e.Line, e.Text, Loc.Get("Profiles_Problem_" + e.Problem)));
        foreach (var e in ipsets.Errors) EditErrors.Add(Loc.Format("Profiles_Error_Ip", e.Line, e.Text, Loc.Get("Profiles_Problem_" + e.Problem)));
        var count = hosts.Valid.Count + ipsets.Valid.Count;
        EditSummary = count == 0 ? Loc.Get("Profiles_Edit_Empty")
            : ipsets.Valid.Count > 0 ? Loc.Format("Profiles_Summary_Ip", hosts.Valid.Count, ipsets.Valid.Count)
            : Loc.Format("Profiles_Summary", hosts.Valid.Count);
        CanSave = EditName.Trim().Length > 0 && count > 0 && EditErrors.Count == 0;
        return (hosts, ipsets);
    }

    [RelayCommand]
    private async Task Save()
    {
        var (hosts, ipsets) = Validate();
        if (!CanSave) return;
        var name = EditName.Trim();
        if (name.Length > 40) name = name[..40];
        var profile = ProfileStore.CreateCustom(_editingId, new LocalizedText { Tr = name, En = name }, hosts.Valid, ipsets.Valid);
        try
        {
            _store.SaveCustom(profile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Cannot save profile");
            await _dialogs.ShowAsync(new DialogRequest { Title = Loc.Get("Profiles_SaveFailed"), Body = ex.Message, ConfirmText = Loc.Get("Common_Ok") });
            return;
        }

        IsEditing = false;
        if (IsEnabled(profile.Id)) await _connection.ApplyProfilesAsync();
    }

    [RelayCommand]
    private void CancelEdit() => IsEditing = false;

    internal async Task DeleteAsync(ProfileCardViewModel card)
    {
        if (!card.IsCustom) return;
        var ok = await _dialogs.ShowAsync(new DialogRequest
        {
            Title = Loc.Format("Profiles_Delete_Title", card.Name),
            Body = Loc.Get("Profiles_Delete_Body"),
            ConfirmText = Loc.Get("Profiles_Delete"),
            CancelText = Loc.Get("Common_Cancel"),
            IsDanger = true,
        });
        if (!ok) return;
        var wasOn = IsEnabled(card.Id);
        card.IsRemoving = true; // itemRemove
        await Task.Delay(180);
        _settings.Update(s =>
        {
            s.EnabledProfiles.Remove(card.Id);
            s.SelectedStrategies.Remove(card.Id);
        });
        _store.DeleteCustom(card.Id);
        if (wasOn) await _connection.ApplyProfilesAsync();
    }

    internal void Export(ProfileCardViewModel card)
    {
        var safe = new string(card.Name.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            FileName = (safe.Length > 0 ? safe : card.Id) + ProfileImportExport.Extension,
            Filter = $"{Loc.Get("Profiles_FileType")}|*{ProfileImportExport.Extension}",
            AddExtension = true,
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            File.WriteAllText(dialog.FileName, ProfileImportExport.Export(card.Profile));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Cannot export profile");
        }
    }

    /// <summary>Opens the editor with the imported data, so the user sees every rejected line before saving.</summary>
    [RelayCommand]
    private async Task Import()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = $"{Loc.Get("Profiles_FileType")}|*{ProfileImportExport.Extension}" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            if (new FileInfo(dialog.FileName).Length > 512 * 1024) throw new InvalidDataException("too large");
            var (name, hosts, ipsets) = ProfileImportExport.Import(await File.ReadAllTextAsync(dialog.FileName));
            _editingId = null;
            EditTitle = Loc.Get("Profiles_Import_Title");
            EditName = name.For(Loc.Instance.LanguageCode);
            EditHosts = string.Join(Environment.NewLine, hosts.Valid.Concat(hosts.Errors.Select(e => e.Text)));
            EditIpsets = string.Join(Environment.NewLine, ipsets.Valid.Concat(ipsets.Errors.Select(e => e.Text)));
            IsEditing = true;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            _logger.LogInformation("Profile import rejected: {Reason}", ex.Message);
            await _dialogs.ShowAsync(new DialogRequest { Title = Loc.Get("Profiles_Import_Failed"), Body = Loc.Get("Profiles_Import_Failed_Body"), ConfirmText = Loc.Get("Common_Ok") });
        }
    }

    private void Rebuild()
    {
        var profiles = _store.All;
        foreach (var gone in Cards.Where(c => profiles.All(p => p.Id != c.Id)).ToList()) Cards.Remove(gone);
        for (var i = 0; i < profiles.Count; i++)
        {
            var existing = Cards.FirstOrDefault(c => c.Id == profiles[i].Id);
            if (existing is null) Cards.Insert(Math.Min(i, Cards.Count), new ProfileCardViewModel(this, profiles[i]));
            else existing.Refresh(profiles[i]);
        }

        RefreshStates();
    }

    private void RefreshStates()
    {
        var status = _connection.Status;
        var active = status.State == ConnectionState.Connected ? status.ActiveProfiles ?? [_connection.PrimaryProfileId] : [];
        var enabled = _settings.Current.EnabledProfiles.Select(_store.Find).Where(p => p is not null).ToList();
        var conflicts = ProfileStore.Conflicts(enabled!);
        foreach (var card in Cards)
        {
            card.Refresh(card.Profile);
            var saved = _settings.Current.SelectedStrategies.GetValueOrDefault(card.Id);
            card.StrategyText = saved is { StrategyIds.Count: > 0 }
                ? Loc.Format("Profiles_Strategy", string.Join(", ", saved.StrategyIds.Select(id => _catalog.Find(id)?.Name?.For(Loc.Instance.LanguageCode) ?? id)))
                : Loc.Get("Profiles_NoStrategy");
            var lost = conflicts.Where(c => c.Loser == card.Id).ToList();
            card.ConflictText = lost.Count == 0 ? null
                : Loc.Format("Profiles_Conflict", string.Join(", ", lost.Select(c => c.Host).Take(3)), _store.Find(lost[0].Winner)?.Name.For(Loc.Instance.LanguageCode) ?? lost[0].Winner);
            card.Badge = !card.IsEnabled ? new StatusItem(StatusKind.Unknown, Loc.Get("Profiles_Off"))
                : active.Contains(card.Id) ? new StatusItem(StatusKind.Ok, Loc.Get("Profiles_Working"))
                : card.Profile.Options.RequiresZapret && status.IsSafeMode ? new StatusItem(StatusKind.Partial, Loc.Get("Profiles_NeedsDriver"))
                : saved is null ? new StatusItem(StatusKind.Info, Loc.Get("Profiles_NeedsSearch"))
                : new StatusItem(StatusKind.Unknown, Loc.Get("Profiles_Waiting"));
        }

        OnPropertyChanged(nameof(IsBusy));
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ferrydpi.App.Localization;
using Ferrydpi.App.Services;

namespace Ferrydpi.App.ViewModels;

/// <summary>One question on the help page. Text comes from the resources, so the page works offline in both languages.</summary>
public sealed partial class HelpTopic(string id) : ObservableObject
{
    public string Id { get; } = id;

    public string Title => Loc.Get($"Help_{Id}_Title");

    /// <summary>Paragraphs ("||" in the resource text).</summary>
    public IReadOnlyList<string> Paragraphs => Loc.Get($"Help_{Id}_Body").Split("||", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    [ObservableProperty] private bool _isHighlighted;

    internal void Relabel()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Paragraphs));
    }
}

/// <summary>Built-in FAQ. Error screens open it at a topic (deep link) with <see cref="Open"/>.</summary>
public sealed partial class HelpViewModel : ObservableObject
{
    public static readonly string[] TopicIds = ["antivirus", "voice", "safemode", "anticheat", "dns", "privacy", "uninstall", "operator"];

    public HelpViewModel()
    {
        Topics = TopicIds.Select(id => new HelpTopic(id)).ToList();
        Loc.Instance.LanguageChanged += (_, _) =>
        {
            foreach (var t in Topics) t.Relabel();
        };
    }

    public IReadOnlyList<HelpTopic> Topics { get; }

    /// <summary>The view scrolls to this topic.</summary>
    public event EventHandler<HelpTopic>? TopicRequested;

    public void Open(string topicId)
    {
        foreach (var t in Topics) t.IsHighlighted = t.Id == topicId;
        if (Topics.FirstOrDefault(t => t.Id == topicId) is { } topic) TopicRequested?.Invoke(this, topic);
    }

    [RelayCommand]
    private static void OpenReleases() => AppActions.OpenUrl($"{AppActions.RepositoryUrl}/releases");

    [RelayCommand]
    private static void ReportIssue() => AppActions.OpenUrl($"{AppActions.RepositoryUrl}/issues/new");
}

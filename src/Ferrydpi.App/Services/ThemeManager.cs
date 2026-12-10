using System.Windows;
using Ferrydpi.Core.Settings;
using Microsoft.Win32;

namespace Ferrydpi.App.Services;

/// <summary>Swaps the token dictionary (light/dark). Follows Windows when the preference is System.</summary>
public sealed class ThemeManager
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private readonly SettingsStore _settings;
    private ResourceDictionary? _tokens;

    public ThemeManager(SettingsStore settings)
    {
        _settings = settings;
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color && _settings.Current.Theme == ThemePreference.System)
            {
                Application.Current.Dispatcher.BeginInvoke(Apply);
            }
        };
    }

    public event EventHandler? ThemeChanged;

    public bool IsDark { get; private set; }

    public void Apply()
    {
        IsDark = _settings.Current.Theme switch
        {
            ThemePreference.Dark => true,
            ThemePreference.Light => false,
            _ => !SystemUsesLightTheme(),
        };

        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var next = new ResourceDictionary { Source = new Uri($"pack://application:,,,/Theme/Tokens.{(IsDark ? "Dark" : "Light")}.xaml") };
        _tokens ??= dictionaries.FirstOrDefault(d => d.Source?.OriginalString.Contains("Tokens.", StringComparison.Ordinal) == true);
        if (_tokens is not null) dictionaries.Remove(_tokens);
        dictionaries.Insert(0, next);
        _tokens = next;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    private static bool SystemUsesLightTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
        return key?.GetValue("AppsUseLightTheme") is not int value || value != 0;
    }
}

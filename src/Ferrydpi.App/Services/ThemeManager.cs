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
            if (e.Category is UserPreferenceCategory.Accessibility or UserPreferenceCategory.Color
                || (e.Category is UserPreferenceCategory.General && _settings.Current.Theme == ThemePreference.System))
            {
                Application.Current.Dispatcher.BeginInvoke(Apply);
            }
        };
    }

    public event EventHandler? ThemeChanged;

    public bool IsDark { get; private set; }

    /// <summary>Windows high contrast is on: system colors win over the chosen theme.</summary>
    public bool IsHighContrast { get; private set; }

    /// <summary>Snapshot mode only: render high contrast without changing the Windows setting.</summary>
    internal bool? HighContrastOverride { get; set; }

    public void Apply()
    {
        IsDark = _settings.Current.Theme switch
        {
            ThemePreference.Dark => true,
            ThemePreference.Light => false,
            _ => !SystemUsesLightTheme(),
        };

        var dictionaries = Application.Current.Resources.MergedDictionaries;
        IsHighContrast = HighContrastOverride ?? SystemParameters.HighContrast;
        var name = IsHighContrast ? "HighContrast" : IsDark ? "Dark" : "Light";
        var next = new ResourceDictionary { Source = new Uri($"pack://application:,,,/Theme/Tokens.{name}.xaml") };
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

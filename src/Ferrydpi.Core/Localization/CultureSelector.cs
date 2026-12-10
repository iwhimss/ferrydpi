using System.Globalization;

namespace Ferrydpi.Core.Localization;

public static class CultureSelector
{
    public static readonly string[] Supported = ["tr", "en"];

    /// <summary>Picks "tr" when Windows is Turkish, otherwise "en", unless the user chose one.</summary>
    public static string Resolve(string? userChoice, CultureInfo? installedUiCulture = null)
    {
        if (userChoice is not null && Supported.Contains(userChoice, StringComparer.OrdinalIgnoreCase))
        {
            return userChoice.ToLowerInvariant();
        }

        var culture = installedUiCulture ?? CultureInfo.InstalledUICulture;
        return culture.TwoLetterISOLanguageName.Equals("tr", StringComparison.OrdinalIgnoreCase) ? "tr" : "en";
    }

    public static CultureInfo ToCulture(string code) => code == "tr" ? new CultureInfo("tr-TR") : new CultureInfo("en-US");
}

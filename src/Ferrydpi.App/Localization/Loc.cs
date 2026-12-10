using System.ComponentModel;
using System.Globalization;
using System.Resources;
using System.Windows.Data;
using System.Windows.Markup;
using Ferrydpi.Core.Localization;

namespace Ferrydpi.App.Localization;

/// <summary>
/// Runtime-switchable string table. XAML binds through <see cref="StrExtension"/>, so changing
/// the language updates every visible string without a restart.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    private static readonly ResourceManager Resources =
        new("Ferrydpi.App.Resources.Strings", typeof(Loc).Assembly);

    private CultureInfo _culture = CultureInfo.CurrentUICulture;

    public static Loc Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? LanguageChanged;

    public string LanguageCode { get; private set; } = "en";

    public CultureInfo Culture => _culture;

    public string this[string key] => Get(key);

    public static string Get(string key) =>
        Resources.GetString(key, Instance._culture) ?? $"[{key}]";

    public static string Format(string key, params object?[] args) =>
        string.Format(Instance._culture, Get(key), args);

    public void SetLanguage(string code)
    {
        LanguageCode = code;
        _culture = CultureSelector.ToCulture(code);
        CultureInfo.CurrentUICulture = _culture;
        CultureInfo.DefaultThreadCurrentUICulture = _culture;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>XAML: <c>Text="{loc:Str Home_Start}"</c>.</summary>
[MarkupExtensionReturnType(typeof(BindingExpression))]
public sealed class StrExtension : MarkupExtension
{
    public StrExtension()
    {
    }

    public StrExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay };
        return binding.ProvideValue(serviceProvider);
    }
}

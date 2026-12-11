using System.Globalization;
using System.Windows.Data;
using Ferrydpi.App.ViewModels;

namespace Ferrydpi.App.Controls;

public sealed class Invert : IValueConverter
{
    public static readonly Invert Instance = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
}

/// <summary>Two-way enum to RadioButton.IsChecked.</summary>
public sealed class EnumEquals : IValueConverter
{
    public static readonly EnumEquals Instance = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => Equals(value, parameter);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? parameter : Binding.DoNothing;
}

public sealed class StatusBrush : IValueConverter
{
    public static readonly StatusBrush Instance = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        new StatusItem((StatusKind)value, string.Empty).Brush;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class InvertVisibility : IValueConverter
{
    public static readonly InvertVisibility Instance = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class InvertBool : IValueConverter
{
    public static readonly InvertBool Instance = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
}

public sealed class NullToCollapsed : IValueConverter
{
    public static readonly NullToCollapsed Instance = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is null ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

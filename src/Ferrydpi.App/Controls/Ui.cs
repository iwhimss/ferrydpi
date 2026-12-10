using System.Windows;
using System.Windows.Media;

namespace Ferrydpi.App.Controls;

/// <summary>Attached properties used by the control templates in Theme/Controls.xaml.</summary>
public static class Ui
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached(
        "Icon", typeof(Geometry), typeof(Ui), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits));

    public static readonly DependencyProperty IsBusyProperty = DependencyProperty.RegisterAttached(
        "IsBusy", typeof(bool), typeof(Ui), new PropertyMetadata(false));

    /// <summary>
    /// WPF draws CornerRadius larger than half the height as an ellipse, so "pill 999" from DESIGN.md
    /// is applied as half the current height instead.
    /// </summary>
    public static readonly DependencyProperty PillProperty = DependencyProperty.RegisterAttached(
        "Pill", typeof(bool), typeof(Ui), new PropertyMetadata(false, OnPillChanged));

    public static bool GetPill(DependencyObject d) => (bool)d.GetValue(PillProperty);

    public static void SetPill(DependencyObject d, bool value) => d.SetValue(PillProperty, value);

    private static void OnPillChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not System.Windows.Controls.Border b || e.NewValue is not true) return;
        void Update() => b.CornerRadius = new CornerRadius(Math.Min(b.ActualHeight, b.ActualWidth) / 2);
        b.SizeChanged += (_, _) => Update();
        Update();
    }

    public static Geometry? GetIcon(DependencyObject d) => (Geometry?)d.GetValue(IconProperty);

    public static void SetIcon(DependencyObject d, Geometry? value) => d.SetValue(IconProperty, value);

    public static bool GetIsBusy(DependencyObject d) => (bool)d.GetValue(IsBusyProperty);

    public static void SetIsBusy(DependencyObject d, bool value) => d.SetValue(IsBusyProperty, value);
}

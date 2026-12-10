using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Ferrydpi.App.Motion;

/// <summary>
/// depthStack page host: the old page recedes (scale 0.94, opacity 0.35, 340 ms out) while the new page
/// slides over it from the tab direction at full width with a shadow (380 ms out).
/// </summary>
public sealed class DepthStackHost : Grid
{
    public static readonly DependencyProperty PageProperty = DependencyProperty.Register(
        nameof(Page), typeof(object), typeof(DepthStackHost), new PropertyMetadata(null, OnPageChanged));

    /// <summary>+1 when the new tab is below/right of the old one, -1 otherwise.</summary>
    public static readonly DependencyProperty DirectionProperty = DependencyProperty.Register(
        nameof(Direction), typeof(int), typeof(DepthStackHost), new PropertyMetadata(1));

    public DepthStackHost()
    {
        ClipToBounds = true;
    }

    public object? Page
    {
        get => GetValue(PageProperty);
        set => SetValue(PageProperty, value);
    }

    public int Direction
    {
        get => (int)GetValue(DirectionProperty);
        set => SetValue(DirectionProperty, value);
    }

    private static void OnPageChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((DepthStackHost)d).Show(e.NewValue);

    private void Show(object? page)
    {
        var incoming = new ContentControl { Content = page, Focusable = false };
        var outgoing = Children.Count > 0 ? (FrameworkElement)Children[^1] : null;
        Children.Add(incoming);

        if (outgoing is null || !IsLoaded || !Motion.Enabled)
        {
            if (outgoing is not null) Children.Remove(outgoing);
            return;
        }

        foreach (var stale in Children.OfType<FrameworkElement>().Where(c => c != incoming && c != outgoing).ToList())
        {
            Children.Remove(stale);
        }

        outgoing.IsHitTestVisible = false;
        var scale = Motion.Scale(outgoing);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, Motion.To(0.94, 340, Motion.Out));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, Motion.To(0.94, 340, Motion.Out));
        outgoing.BeginAnimation(OpacityProperty, Motion.To(0.35, 340, Motion.Out));

        incoming.Background = (Brush)FindResource("Brush.Background");
        incoming.Effect = (Effect)FindResource("Shadow.Card");
        var (t, _) = Motion.TranslateRotate(incoming);
        var width = Math.Max(ActualWidth, 400);
        var slide = Motion.FromTo(Direction * width, 0, 380, Motion.Out);
        slide.Completed += (_, _) =>
        {
            Children.Remove(outgoing);
            incoming.Effect = null;
        };
        t.BeginAnimation(TranslateTransform.XProperty, slide);
    }
}

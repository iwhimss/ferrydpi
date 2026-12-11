using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Ferrydpi.App.Motion;

/// <summary>
/// Named motions from docs/DESIGN.md (pressSpring, slideSwap, depthStack, floatRise, slideHighlight,
/// panelOpen, itemRemove). Every animation in the app goes through here. When Windows animation
/// effects are off, motions jump to their end state (feedback falls back to a 120 ms fade).
/// </summary>
public static class Motion
{
    public static readonly IEasingFunction Out = Freeze(new QuinticEase { EasingMode = EasingMode.EaseOut });
    public static readonly IEasingFunction In = Freeze(new CubicEase { EasingMode = EasingMode.EaseIn });
    public static readonly IEasingFunction Spring = Freeze(new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 });
    public static readonly IEasingFunction Dock = Freeze(new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 });
    public static readonly IEasingFunction Sway = Freeze(new SineEase { EasingMode = EasingMode.EaseInOut });

    private static bool? _enabledOverride;

    /// <summary>False when Windows "Animation effects" is off.</summary>
    public static bool Enabled => _enabledOverride ?? SystemParameters.ClientAreaAnimation;

    /// <summary>For tests and screenshots.</summary>
    public static void OverrideEnabled(bool? enabled) => _enabledOverride = enabled;

    public static Duration Ms(double ms) => new(TimeSpan.FromMilliseconds(Enabled ? ms : 0));

    public static DoubleAnimation To(double to, double ms, IEasingFunction ease, double delayMs = 0) => new(to, Ms(ms))
    {
        EasingFunction = ease,
        BeginTime = TimeSpan.FromMilliseconds(Enabled ? delayMs : 0),
    };

    public static DoubleAnimation FromTo(double from, double to, double ms, IEasingFunction ease, double delayMs = 0) => new(from, to, Ms(ms))
    {
        EasingFunction = ease,
        BeginTime = TimeSpan.FromMilliseconds(Enabled ? delayMs : 0),
    };

    // ---------- pressSpring ----------
    public static readonly DependencyProperty PressSpringProperty = DependencyProperty.RegisterAttached(
        "PressSpring", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnPressSpringChanged));

    public static bool GetPressSpring(DependencyObject d) => (bool)d.GetValue(PressSpringProperty);

    public static void SetPressSpring(DependencyObject d, bool value) => d.SetValue(PressSpringProperty, value);

    private static void OnPressSpringChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement el || e.NewValue is not true) return;
        el.RenderTransformOrigin = new Point(0.5, 0.5);
        el.PreviewMouseLeftButtonDown += (_, _) => Press(el, true);
        el.PreviewMouseLeftButtonUp += (_, _) => Press(el, false);
        el.MouseLeave += (_, _) => Press(el, false);
        el.PreviewKeyDown += (_, k) => { if (k.Key is Key.Space or Key.Enter && !k.IsRepeat) Press(el, true); };
        el.PreviewKeyUp += (_, k) => { if (k.Key is Key.Space or Key.Enter) Press(el, false); };
    }

    private static void Press(FrameworkElement el, bool down)
    {
        var scale = Scale(el);
        if (!down && scale.ScaleX >= 1) return;
        var anim = down ? To(0.94, 120, Out) : To(1, 350, Spring);
        if (!Enabled) anim = To(down ? 0.97 : 1, 0, Out);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
    }

    // ---------- floatRise ----------
    public static readonly DependencyProperty FloatRiseProperty = DependencyProperty.RegisterAttached(
        "FloatRise", typeof(int), typeof(Motion), new PropertyMetadata(-1, OnFloatRiseChanged));

    /// <summary>Set to the card's index (0, 1, 2...) for the 90 ms stagger. Plays once per element.</summary>
    public static int GetFloatRise(DependencyObject d) => (int)d.GetValue(FloatRiseProperty);

    public static void SetFloatRise(DependencyObject d, int value) => d.SetValue(FloatRiseProperty, value);

    private static void OnFloatRiseChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement el || (int)e.NewValue < 0) return;
        var played = false;
        el.Loaded += (_, _) =>
        {
            if (played) return;
            played = true;
            FloatRise(el, GetFloatRise(el) * 90);
        };
    }

    public static void FloatRise(FrameworkElement el, double delayMs = 0)
    {
        if (!Enabled) return;
        var (translate, rotate) = TranslateRotate(el);
        var begin = TimeSpan.FromMilliseconds(delayMs);
        var duration = TimeSpan.FromMilliseconds(900);

        DoubleAnimationUsingKeyFrames Frames(params (double t, double v)[] points)
        {
            var a = new DoubleAnimationUsingKeyFrames { BeginTime = begin, Duration = duration };
            foreach (var (t, v) in points)
            {
                a.KeyFrames.Add(new EasingDoubleKeyFrame(v, KeyTime.FromPercent(t), Sway));
            }

            return a;
        }

        el.Opacity = 0;
        translate.Y = 28;
        rotate.Angle = -3;
        translate.BeginAnimation(TranslateTransform.YProperty, Frames((0, 28), (0.55, -6), (0.8, 2), (1, 0)));
        rotate.BeginAnimation(RotateTransform.AngleProperty, Frames((0, -3), (0.55, 1.5), (0.8, -0.6), (1, 0)));
        el.BeginAnimation(UIElement.OpacityProperty, Frames((0, 0), (0.35, 1), (1, 1)));
    }

    // ---------- itemRemove (profile / list item deleted) ----------
    public static readonly DependencyProperty ItemRemoveProperty = DependencyProperty.RegisterAttached(
        "ItemRemove", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnItemRemoveChanged));

    /// <summary>Bind to the item's "being removed" flag: scale 0.96 and fade out (160 ms, in), then the space closes.</summary>
    public static bool GetItemRemove(DependencyObject d) => (bool)d.GetValue(ItemRemoveProperty);

    public static void SetItemRemove(DependencyObject d, bool value) => d.SetValue(ItemRemoveProperty, value);

    private static void OnItemRemoveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement el || e.NewValue is not true) return;
        if (!Enabled)
        {
            el.Visibility = Visibility.Collapsed;
            return;
        }

        var scale = new ScaleTransform(1, 1);
        el.RenderTransformOrigin = new Point(0.5, 0.5);
        el.RenderTransform = scale;
        var fade = To(0, 160, In);
        fade.Completed += (_, _) => el.Visibility = Visibility.Collapsed;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, To(0.96, 160, In));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, To(0.96, 160, In));
        el.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    // ---------- slideHighlight (new log row) ----------
    public static readonly DependencyProperty SlideHighlightProperty = DependencyProperty.RegisterAttached(
        "SlideHighlight", typeof(bool), typeof(Motion), new PropertyMetadata(false));

    public static bool GetSlideHighlight(DependencyObject d) => (bool)d.GetValue(SlideHighlightProperty);

    /// <summary>The view model sets this true only for rows that arrived live, not for history.</summary>
    public static void SetSlideHighlight(DependencyObject d, bool value) => d.SetValue(SlideHighlightProperty, value);

    public static void SlideHighlight(Border row)
    {
        if (!Enabled) return;
        var (translate, _) = TranslateRotate(row);
        translate.BeginAnimation(TranslateTransform.YProperty, FromTo(-12, 0, 240, Out));
        var highlight = ((SolidColorBrush)row.FindResource("Brush.AccentHighlight")).Clone();
        row.Background = highlight;
        highlight.BeginAnimation(Brush.OpacityProperty, FromTo(1, 0, 1200, Out));
    }

    // ---------- panelOpen ----------
    public static void PanelOpen(FrameworkElement panel, FrameworkElement scrim)
    {
        var scale = Scale(panel);
        scrim.BeginAnimation(UIElement.OpacityProperty, FromTo(0, 1, Enabled ? 220 : 120, Out));
        panel.BeginAnimation(UIElement.OpacityProperty, FromTo(0, 1, Enabled ? 220 : 120, Out));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, FromTo(0.96, 1, 220, Out));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, FromTo(0.96, 1, 220, Out));
    }

    public static Task PanelClose(FrameworkElement panel, FrameworkElement scrim)
    {
        var scale = Scale(panel);
        var fade = FromTo(1, 0, Enabled ? 160 : 120, In);
        var done = Completion(fade);
        scrim.BeginAnimation(UIElement.OpacityProperty, FromTo(1, 0, Enabled ? 160 : 120, In));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, To(0.98, 160, In));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, To(0.98, 160, In));
        panel.BeginAnimation(UIElement.OpacityProperty, fade);
        return done;
    }

    // ---------- itemRemove ----------
    public static Task ItemRemove(FrameworkElement el)
    {
        var scale = Scale(el);
        var fade = To(0, 160, In);
        var done = Completion(fade);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, To(0.96, 160, In));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, To(0.96, 160, In));
        el.BeginAnimation(UIElement.OpacityProperty, fade);
        return done;
    }

    // ---------- helpers ----------
    public static Task Completion(Timeline timeline)
    {
        var tcs = new TaskCompletionSource();
        timeline.Completed += (_, _) => tcs.TrySetResult();
        return tcs.Task;
    }

    public static ScaleTransform Scale(UIElement el)
    {
        el.RenderTransformOrigin = new Point(0.5, 0.5);
        var group = Group(el);
        var scale = group.Children.OfType<ScaleTransform>().FirstOrDefault();
        if (scale is null)
        {
            scale = new ScaleTransform();
            group.Children.Insert(0, scale);
        }

        return scale;
    }

    public static (TranslateTransform, RotateTransform) TranslateRotate(UIElement el)
    {
        el.RenderTransformOrigin = new Point(0.5, 0.5);
        var group = Group(el);
        var t = group.Children.OfType<TranslateTransform>().FirstOrDefault();
        if (t is null)
        {
            t = new TranslateTransform();
            group.Children.Add(t);
        }

        var r = group.Children.OfType<RotateTransform>().FirstOrDefault();
        if (r is null)
        {
            r = new RotateTransform();
            group.Children.Add(r);
        }

        return (t, r);
    }

    private static TransformGroup Group(UIElement el)
    {
        if (el.RenderTransform is TransformGroup { IsFrozen: false } g) return g;
        g = new TransformGroup();
        el.RenderTransform = g;
        return g;
    }

    private static T Freeze<T>(T f)
        where T : Freezable
    {
        f.Freeze();
        return f;
    }
}

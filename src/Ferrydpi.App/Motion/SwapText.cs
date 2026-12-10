using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Ferrydpi.App.Motion;

/// <summary>
/// slideSwap: the old text slides up and out (200 ms, in), the new one rises from below with a spring
/// (320 ms, 80 ms delay). The box clips the overflow. Used for status titles, button labels and counters.
/// </summary>
public sealed class SwapText : Grid
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(SwapText), new PropertyMetadata(string.Empty, OnTextChanged));

    public static readonly DependencyProperty TextStyleProperty = DependencyProperty.Register(
        nameof(TextStyle), typeof(Style), typeof(SwapText), new PropertyMetadata(null, (d, _) => ((SwapText)d).ApplyStyle()));

    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(SwapText), new PropertyMetadata(null, (d, _) => ((SwapText)d).ApplyStyle()));

    public static readonly DependencyProperty TextAlignmentProperty = DependencyProperty.Register(
        nameof(TextAlignment), typeof(TextAlignment), typeof(SwapText), new PropertyMetadata(TextAlignment.Left, (d, _) => ((SwapText)d).ApplyStyle()));

    private TextBlock _current;

    public SwapText()
    {
        ClipToBounds = true;
        _current = Make(string.Empty);
        Children.Add(_current);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public Style? TextStyle
    {
        get => (Style?)GetValue(TextStyleProperty);
        set => SetValue(TextStyleProperty, value);
    }

    public Brush? Foreground
    {
        get => (Brush?)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public TextAlignment TextAlignment
    {
        get => (TextAlignment)GetValue(TextAlignmentProperty);
        set => SetValue(TextAlignmentProperty, value);
    }

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((SwapText)d).Swap((string?)e.NewValue ?? string.Empty);

    private void Swap(string text)
    {
        var old = _current;
        if (!IsLoaded || !Motion.Enabled)
        {
            old.Text = text;
            return;
        }

        _current = Make(text);
        Children.Add(_current);
        var h = Math.Max(ActualHeight, 20);

        var (oldT, _) = Motion.TranslateRotate(old);
        var exit = Motion.To(-h, 200, Motion.In);
        exit.Completed += (_, _) => Children.Remove(old);
        oldT.BeginAnimation(TranslateTransform.YProperty, exit);
        old.BeginAnimation(OpacityProperty, Motion.To(0, 200, Motion.In));

        var (newT, _) = Motion.TranslateRotate(_current);
        newT.Y = h;
        newT.BeginAnimation(TranslateTransform.YProperty, Motion.FromTo(h, 0, 320, Motion.Spring, 80));
    }

    private TextBlock Make(string text)
    {
        var tb = new TextBlock { Text = text };
        Apply(tb);
        return tb;
    }

    private void ApplyStyle()
    {
        foreach (var tb in Children.OfType<TextBlock>())
        {
            Apply(tb);
        }
    }

    private void Apply(TextBlock tb)
    {
        if (TextStyle is not null) tb.Style = TextStyle;
        if (Foreground is not null) tb.Foreground = Foreground;
        tb.TextAlignment = TextAlignment;
        tb.TextWrapping = TextWrapping.NoWrap;
        tb.TextTrimming = TextTrimming.CharacterEllipsis;
    }
}

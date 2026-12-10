using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Ferrydpi.App.Localization;
using M = Ferrydpi.App.Motion.Motion;

namespace Ferrydpi.App.Controls;

public enum SceneState { Stopped, Searching, Connected, Error }

/// <summary>
/// The signature ferryCrossing scene (docs/DESIGN.md). Stopped: at the left pier, calm water, lamps off.
/// Searching: shuttles 0-120 px, sways, smoke and wake, waves drift, left lamp accent.
/// Connected: docks 160 px at the right pier, rope, right lamp success + two rings. Error: back to the left pier.
/// </summary>
public partial class FerryScene : UserControl
{
    public static readonly DependencyProperty StateProperty = DependencyProperty.Register(
        nameof(State), typeof(SceneState), typeof(FerryScene), new PropertyMetadata(SceneState.Stopped, (d, _) => ((FerryScene)d).Apply()));

    private const double DockX = 160;

    public FerryScene()
    {
        InitializeComponent();
        Loaded += (_, _) => Apply(initial: true);
        Loc.Instance.LanguageChanged += (_, _) => UpdateName();
    }

    public SceneState State
    {
        get => (SceneState)GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    private void Apply(bool initial = false)
    {
        if (!IsLoaded) return;
        UpdateName();
        StopLoops();
        var animate = M.Enabled && !initial;

        switch (State)
        {
            case SceneState.Stopped:
                MoveTo(0, animate ? 900 : 0, M.Dock);
                Lamp(LeftLamp, 0, animate);
                Lamp(RightLamp, 0, animate);
                SetRope(false, animate);
                break;

            case SceneState.Searching:
                Lamp(RightLamp, 0, animate);
                SetRope(false, animate);
                LeftLamp.SetResourceReference(Shape.FillProperty, "Brush.Accent");
                Lamp(LeftLamp, 1, animate);
                if (M.Enabled) StartSearchLoops();
                else MoveTo(60, 0, M.Out);
                break;

            case SceneState.Connected:
                Lamp(LeftLamp, 0, animate);
                MoveTo(DockX, animate ? 1400 : 0, M.Dock);
                RightLamp.BeginAnimation(OpacityProperty, M.To(1, 300, M.Out, animate ? 1200 : 0));
                SetRope(true, animate);
                if (animate)
                {
                    Ring(Ring1, 1200);
                    Ring(Ring2, 1550);
                }

                break;

            case SceneState.Error:
                Lamp(RightLamp, 0, animate);
                SetRope(false, animate);
                LeftLamp.SetResourceReference(Shape.FillProperty, "Brush.Error");
                Lamp(LeftLamp, 1, animate);
                MoveTo(0, animate ? 900 : 0, M.Dock);
                break;
        }
    }

    private void StartSearchLoops()
    {
        var shuttle = new DoubleAnimation(0, 120, TimeSpan.FromSeconds(3)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = M.Sway };
        FerryMove.BeginAnimation(TranslateTransform.XProperty, shuttle);

        var sway = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(1.6), RepeatBehavior = RepeatBehavior.Forever };
        sway.KeyFrames.Add(new EasingDoubleKeyFrame(-1.8, KeyTime.FromPercent(0.25), M.Sway));
        sway.KeyFrames.Add(new EasingDoubleKeyFrame(1.8, KeyTime.FromPercent(0.75), M.Sway));
        sway.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1), M.Sway));
        FerrySway.BeginAnimation(RotateTransform.AngleProperty, sway);

        WaveFrontShift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, -120, TimeSpan.FromSeconds(6)) { RepeatBehavior = RepeatBehavior.Forever });
        WaveBackShift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-150, 0, TimeSpan.FromSeconds(9)) { RepeatBehavior = RepeatBehavior.Forever });

        Wake.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 0.9, TimeSpan.FromSeconds(0.9)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });

        Puff(Smoke1, 0);
        Puff(Smoke2, 600);
        Puff(Smoke3, 1200);
    }

    private static void Puff(Ellipse e, double delayMs)
    {
        var group = (TransformGroup)e.RenderTransform;
        var scale = (ScaleTransform)group.Children[0];
        var move = (TranslateTransform)group.Children[1];
        var period = TimeSpan.FromSeconds(1.8);
        Timeline Loop(DoubleAnimation a)
        {
            a.BeginTime = TimeSpan.FromMilliseconds(delayMs);
            a.RepeatBehavior = RepeatBehavior.Forever;
            a.EasingFunction = M.Out;
            return a;
        }

        move.BeginAnimation(TranslateTransform.YProperty, (AnimationTimeline)Loop(new DoubleAnimation(0, -22, period)));
        move.BeginAnimation(TranslateTransform.XProperty, (AnimationTimeline)Loop(new DoubleAnimation(0, -10, period)));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, (AnimationTimeline)Loop(new DoubleAnimation(0.6, 1.6, period)));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, (AnimationTimeline)Loop(new DoubleAnimation(0.6, 1.6, period)));
        e.BeginAnimation(OpacityProperty, (AnimationTimeline)Loop(new DoubleAnimation(0.8, 0, period)));
    }

    private void StopLoops()
    {
        var x = FerryMove.X;
        FerryMove.BeginAnimation(TranslateTransform.XProperty, null);
        FerryMove.X = x;
        FerrySway.BeginAnimation(RotateTransform.AngleProperty, M.To(0, 400, M.Out));
        WaveFrontShift.BeginAnimation(TranslateTransform.XProperty, null);
        WaveBackShift.BeginAnimation(TranslateTransform.XProperty, null);
        Wake.BeginAnimation(OpacityProperty, M.To(0, 300, M.Out));
        foreach (var smoke in new[] { Smoke1, Smoke2, Smoke3 })
        {
            smoke.BeginAnimation(OpacityProperty, M.To(0, 300, M.Out));
        }
    }

    private void MoveTo(double x, double ms, IEasingFunction ease) =>
        FerryMove.BeginAnimation(TranslateTransform.XProperty, M.To(x, ms, ease));

    private static void Lamp(Ellipse lamp, double opacity, bool animate) =>
        lamp.BeginAnimation(OpacityProperty, M.To(opacity, animate ? 300 : 0, M.Out));

    private void SetRope(bool visible, bool animate)
    {
        // Bow tip in scene coordinates at the docked position, to the bollard on the right pier.
        Rope.X1 = 58 + 120 + DockX;
        Rope.Y1 = 112;
        Rope.Y2 = 110;
        if (!visible)
        {
            Rope.BeginAnimation(OpacityProperty, M.To(0, animate ? 200 : 0, M.In));
            return;
        }

        Rope.Opacity = 1;
        Rope.BeginAnimation(Line.X2Property, M.FromTo(Rope.X1, 352, 400, M.Out, animate ? 1300 : 0));
        if (!animate) Rope.BeginAnimation(Line.X2Property, M.FromTo(352, 352, 0, M.Out));
    }

    private static void Ring(Ellipse ring, double delayMs)
    {
        var scale = (ScaleTransform)ring.RenderTransform;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, M.FromTo(1, 3, 1400, M.Out, delayMs));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, M.FromTo(1, 3, 1400, M.Out, delayMs));
        var fade = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(delayMs), Duration = TimeSpan.FromMilliseconds(1400) };
        fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.7, KeyTime.FromPercent(0)));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1), M.Out));
        ring.BeginAnimation(OpacityProperty, fade);
    }

    private void UpdateName() =>
        AutomationProperties.SetName(this, Loc.Get("Scene_" + State));
}

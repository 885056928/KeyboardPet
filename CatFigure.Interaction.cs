using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace KeyboardPet;

internal enum CatHoverAction
{
    Sit,
    Tilt,
    Blink,
    WagTail
}

public partial class CatFigure
{
    internal bool HitArtwork(Point point) => VisualTreeHelper.HitTest(FigureArtwork, point) is not null;

    internal void PlayHoverAction(CatHoverAction action)
    {
        ResetInteraction();
        switch (action)
        {
            case CatHoverAction.Sit:
                PlayMotion(FigureScale, ScaleTransform.ScaleYProperty, (0, 1), (180, 0.86), (430, 0.89), (680, 1));
                PlayMotion(FigureScale, ScaleTransform.ScaleXProperty, (0, 1), (180, 1.06), (430, 1.03), (680, 1));
                PlayMotion(FigureOffset, TranslateTransform.YProperty, (0, 0), (180, 4), (430, 3), (680, 0));
                break;
            case CatHoverAction.Tilt:
                double angle = Random.Shared.Next(2) == 0 ? -9 : 9;
                PlayMotion(FigureTilt, RotateTransform.AngleProperty, (0, 0), (210, angle), (440, angle * 0.85), (670, 0));
                break;
            case CatHoverAction.Blink:
                PlayMotion(EyeBlink, ScaleTransform.ScaleYProperty, (0, 1), (85, 0.12), (190, 1), (350, 0.12), (470, 1));
                break;
            case CatHoverAction.WagTail:
                PlayMotion(TailWag, RotateTransform.AngleProperty, (0, 0), (145, -14), (310, 9), (470, -10), (635, 0));
                break;
        }
    }

    internal void SetDragPose(bool lifted)
    {
        TransitionPose(FigureOffset, TranslateTransform.YProperty, lifted ? -15 : 0, lifted);
        TransitionPose(FigureTilt, RotateTransform.AngleProperty, lifted ? 5 : 0, lifted);
        TransitionPose(FigureScale, ScaleTransform.ScaleYProperty, lifted ? 1.04 : 1, lifted);
        TransitionPose(TailWag, RotateTransform.AngleProperty, lifted ? -12 : 0, lifted);
    }

    internal void ResetInteraction()
    {
        FigureScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        FigureScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        FigureOffset.BeginAnimation(TranslateTransform.YProperty, null);
        FigureTilt.BeginAnimation(RotateTransform.AngleProperty, null);
        EyeBlink.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        TailWag.BeginAnimation(RotateTransform.AngleProperty, null);
    }

    private static void PlayMotion(Animatable element, DependencyProperty property,
        params (int Milliseconds, double Value)[] poses)
    {
        var animation = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        var easing = new QuadraticEase { EasingMode = EasingMode.EaseInOut };
        foreach (var (milliseconds, value) in poses)
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(value, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(milliseconds)), easing));

        element.BeginAnimation(property, animation);
    }

    private static void TransitionPose(Animatable element, DependencyProperty property, double value, bool lifted)
    {
        // 以当前动画值起步，松手后回到正常姿态，避免拖动动画中途切换时跳动。
        var animation = new DoubleAnimation((double)element.GetValue(property), value,
            TimeSpan.FromMilliseconds(lifted ? 135 : 185))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = lifted ? FillBehavior.HoldEnd : FillBehavior.Stop
        };
        element.BeginAnimation(property, animation);
    }
}

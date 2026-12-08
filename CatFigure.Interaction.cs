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
    private const double SleepHeight = 0.56;
    private const double SleepWidth = 1.12;
    private const double SleepTilt = -6;
    private const double SleepOffset = 8;
    private const double SleepTail = 24;
    private const int SleepTransition = 420;
    private const int WakeDuration = 850;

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

    internal void SetSleepPose()
    {
        OpenEyes.Visibility = Visibility.Collapsed;
        SleepingEyes.Visibility = Visibility.Visible;

        TransitionPose(FigureScale, ScaleTransform.ScaleYProperty, SleepHeight, SleepTransition, holdEnd: true);
        TransitionPose(FigureScale, ScaleTransform.ScaleXProperty, SleepWidth, SleepTransition, holdEnd: true);
        TransitionPose(FigureTilt, RotateTransform.AngleProperty, SleepTilt, SleepTransition, holdEnd: true);
        TransitionPose(FigureOffset, TranslateTransform.YProperty, SleepOffset, SleepTransition, holdEnd: true);
        TransitionPose(TailWag, RotateTransform.AngleProperty, SleepTail, SleepTransition, holdEnd: true);
    }

    internal void PlayWakeStretch(TranslateTransform leftPaw, TranslateTransform rightPaw, Action completed)
    {
        OpenEyes.Visibility = Visibility.Visible;
        SleepingEyes.Visibility = Visibility.Collapsed;

        PlayMotion(EyeBlink, ScaleTransform.ScaleYProperty, (0, 0.12), (250, 0.36), (470, 1));
        PlayMotion(FigureScale, ScaleTransform.ScaleYProperty, (0, FigureScale.ScaleY), (450, 1.10), (WakeDuration, 1));
        PlayMotion(FigureScale, ScaleTransform.ScaleXProperty, (0, FigureScale.ScaleX), (450, 0.93), (WakeDuration, 1));
        PlayMotion(FigureTilt, RotateTransform.AngleProperty, (0, FigureTilt.Angle), (450, 4), (WakeDuration, 0));
        PlayMotion(TailWag, RotateTransform.AngleProperty, (0, TailWag.Angle), (450, -22), (WakeDuration, 0));
        PlayMotion(leftPaw, TranslateTransform.YProperty, (0, 0), (380, 12), (600, 12), (WakeDuration, 0));
        PlayMotion(rightPaw, TranslateTransform.YProperty, (0, 0), (420, 12), (620, 12), (WakeDuration, 0));

        // 等实际动画完成再恢复反馈，避免计时器与绘制帧不同步。
        var end = CreateMotion((0, FigureOffset.Y), (410, -1), (WakeDuration, 0));
        end.Completed += (_, _) => completed();
        FigureOffset.BeginAnimation(TranslateTransform.YProperty, end);
    }

    internal void ClearSleepPose()
    {
        SleepingEyes.Visibility = Visibility.Collapsed;
        OpenEyes.Visibility = Visibility.Visible;
        ResetInteraction();
    }

    private static void PlayMotion(Animatable element, DependencyProperty property,
        params (int Milliseconds, double Value)[] poses) => element.BeginAnimation(property, CreateMotion(poses));

    private static DoubleAnimationUsingKeyFrames CreateMotion(params (int Milliseconds, double Value)[] poses)
    {
        var animation = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        var easing = new QuadraticEase { EasingMode = EasingMode.EaseInOut };
        foreach (var (milliseconds, value) in poses)
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(value, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(milliseconds)), easing));

        return animation;
    }

    private static void TransitionPose(Animatable element, DependencyProperty property, double value, bool lifted) =>
        TransitionPose(element, property, value, lifted ? 135 : 185, holdEnd: lifted);

    private static void TransitionPose(Animatable element, DependencyProperty property, double value, int milliseconds, bool holdEnd)
    {
        // 以当前动画值起步，避免拖动或坐下动画中途切换时跳动。
        var animation = new DoubleAnimation((double)element.GetValue(property), value, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = holdEnd ? FillBehavior.HoldEnd : FillBehavior.Stop
        };
        element.BeginAnimation(property, animation);
    }
}

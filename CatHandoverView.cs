using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KeyboardPet;

public sealed class CatHandoverView : Canvas
{
    public CatHandoverView()
    {
        Visibility = Visibility.Collapsed;
        ClipToBounds = true;
        _outgoing = AddActor();
        _incoming = AddActor();
    }

    private const double EnterEnd = 0.86;
    private const double StandoffEnd = 1.60;
    private const double HandoverEnd = 2.48;
    private const double SideOffset = 53;
    private const double StandoffScale = 0.68;

    private readonly CatFigure _outgoing;
    private readonly CatFigure _incoming;
    private readonly Stopwatch _elapsed = new();
    private Action? _completed;
    private bool _mirror;

    internal void SetMirror(bool mirror) => _mirror = mirror;

    internal void Play(CatPalette outgoing, CatPalette incoming, Action completed)
    {
        Stop();
        outgoing.Apply(_outgoing.Resources);
        incoming.Apply(_incoming.Resources);
        _completed = completed;
        RenderAt(0);
        Visibility = Visibility.Visible;
        _elapsed.Restart();
        CompositionTarget.Rendering += OnRendering;
    }

    internal void Stop()
    {
        if (_completed is not null)
        {
            CompositionTarget.Rendering -= OnRendering;
            _elapsed.Stop();
            _completed = null;
        }

        Visibility = Visibility.Collapsed;
    }

    private CatFigure AddActor()
    {
        var actor = new CatFigure();
        actor.ShowHandoverPaws();
        SetLeft(actor, 27);
        Children.Add(actor);
        return actor;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        double seconds = _elapsed.Elapsed.TotalSeconds;
        if (seconds < HandoverEnd)
        {
            RenderAt(seconds);
            return;
        }

        Action? completed = _completed;
        Stop();
        completed?.Invoke();
    }

    private void RenderAt(double seconds)
    {
        // 演员的位移用屏幕左右表示，现实镜像只翻转猫咪自身的画面。
        if (seconds < EnterEnd)
        {
            double step = seconds / EnterEnd;
            double progress = Ease(step);
            Place(_incoming, Mix(-220, -SideOffset, progress), StandoffScale,
                7 * progress, stride: Walk(step), gaze: 5 * progress);
            Place(_outgoing, SideOffset * progress, Mix(1, StandoffScale, progress),
                -7 * progress, gaze: -5 * progress);
            return;
        }

        if (seconds < StandoffEnd)
        {
            Place(_incoming, -SideOffset, StandoffScale, 7, gaze: 5);
            Place(_outgoing, SideOffset, StandoffScale, -7, gaze: -5);
            return;
        }

        double exitStep = Math.Clamp((seconds - StandoffEnd) / (HandoverEnd - StandoffEnd), 0, 1);
        double leaving = Ease(exitStep);
        Place(_outgoing, Mix(SideOffset, 232, leaving), StandoffScale,
            -7 * (1 - leaving), stride: Walk(exitStep), gaze: -5 * (1 - leaving));
        Place(_incoming, Mix(-SideOffset, 0, leaving), Mix(StandoffScale, 1, leaving),
            7 * (1 - leaving), stride: Walk(exitStep) * 0.45, gaze: 5 * (1 - leaving));
    }

    private void Place(CatFigure actor, double x, double scale, double tilt, double stride = 0, double gaze = 0) =>
        actor.SetPose(x, scale, tilt, _mirror, stride, gaze);

    private static double Ease(double progress) => progress * progress * (3 - 2 * progress);

    private static double Mix(double start, double end, double progress) => start + (end - start) * progress;

    private static double Walk(double progress) => Math.Sin(progress * 8 * Math.PI) * Math.Sin(progress * Math.PI);
}

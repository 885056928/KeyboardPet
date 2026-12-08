using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ScreenPoint = System.Drawing.Point;

namespace KeyboardPet;

public partial class MainWindow
{
    private static readonly CatHoverAction[] HoverActions = Enum.GetValues<CatHoverAction>();
    private static readonly TimeSpan HoverDelay = TimeSpan.FromMilliseconds(220);

    private readonly DispatcherTimer _hoverTimer;
    private bool _pointerOverCat;
    private bool _hoverPlayed;
    private CatHoverAction? _lastHoverAction;
    private PetDrag? _petDrag;

    private void ObservePetHoverAtCursor()
    {
        if (IsClickThroughEnabled && !IsInputSyncPaused
            && RawInputSource.TryGetCursorPosition(out Point cursor))
            ObservePetHover(cursor);
    }

    private void ObservePetHover(Point cursor)
    {
        bool overCat = CanHoverOverCat(cursor);
        if (_pointerOverCat == overCat)
            return;

        _pointerOverCat = overCat;
        _hoverPlayed = false;
        _hoverTimer.Stop();
        if (overCat)
            _hoverTimer.Start();
    }

    private bool CanHoverOverCat(Point cursor) =>
        IsClickThroughEnabled && !IsInputSyncPaused && _petRestState == PetRestState.Awake && RestingCat.IsVisible
        && RestingCat.HitArtwork(RestingCat.PointFromScreen(cursor));

    private void OnPetHoverDelayElapsed(object? sender, EventArgs e)
    {
        _hoverTimer.Stop();
        if (RawInputSource.TryGetCursorPosition(out Point cursor))
            CompletePetHover(cursor);
        else
            ResetPetHover();
    }

    private void CompletePetHover(Point cursor)
    {
        _hoverTimer.Stop();
        if (!_pointerOverCat || _hoverPlayed || !CanHoverOverCat(cursor))
        {
            ObservePetHover(cursor);
            return;
        }

        // 每次进入只播一次，并跳过上一次动作，让离开后再次悬停有变化。
        int previous = Array.IndexOf(HoverActions, _lastHoverAction.GetValueOrDefault());
        int index = Random.Shared.Next(HoverActions.Length - (_lastHoverAction.HasValue ? 1 : 0));
        if (_lastHoverAction.HasValue && index >= previous)
            index++;

        _hoverPlayed = true;
        CatHoverAction action = HoverActions[index];
        _lastHoverAction = action;
        RestingCat.PlayHoverAction(action);
    }

    private void ResetPetHover()
    {
        _hoverTimer.Stop();
        _pointerOverCat = false;
        _hoverPlayed = false;
        if (_petDrag?.HasMoved != true && _petRestState == PetRestState.Awake)
            RestingCat.ResetInteraction();
    }

    private void DragPet(object sender, MouseButtonEventArgs e)
    {
        if (RawInputSource.TryGetCursorPosition(out Point cursor) && BeginPetDrag(cursor))
            e.Handled = true;
    }

    private bool BeginPetDrag(Point cursor)
    {
        if (IsClickThroughEnabled || _petDrag is not null || _windowSource is not { IsDisposed: false } source)
            return false;

        try
        {
            ScreenPoint start = DesktopWindowPlacement.ReadBounds(source.Handle).Location;
            DpiScale dpi = VisualTreeHelper.GetDpi(this);
            if (!CaptureMouse())
                return false;

            _petDrag = new PetDrag(source.Handle, _displayLayout, start, cursor,
                SystemParameters.MinimumHorizontalDragDistance * dpi.DpiScaleX,
                SystemParameters.MinimumVerticalDragDistance * dpi.DpiScaleY);
            return true;
        }
        catch (Win32Exception exception)
        {
            Trace.TraceWarning("无法开始拖动桌宠。{0}", exception.Message);
            return false;
        }
    }

    private void TrackPetDrag(object sender, MouseEventArgs e)
    {
        if (_petDrag is null)
            return;

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            FinishPetDrag(savePosition: true);
            return;
        }

        if (RawInputSource.TryGetCursorPosition(out Point cursor))
            MovePetDrag(cursor);
        e.Handled = true;
    }

    private void MovePetDrag(Point cursor)
    {
        if (_petDrag is not { } drag)
            return;

        Vector delta = cursor - drag.Cursor;
        if (!drag.HasMoved && Math.Abs(delta.X) < drag.HorizontalThreshold && Math.Abs(delta.Y) < drag.VerticalThreshold)
            return;

        // 用屏幕像素直接移动真实窗口，跨屏拖动时也不依赖系统拖动框。
        var target = new ScreenPoint(drag.Start.X + (int)delta.X, drag.Start.Y + (int)delta.Y);
        if (target == drag.LastPosition)
            return;

        try
        {
            DesktopWindowPlacement.MoveTo(drag.Handle, target);
        }
        catch (Win32Exception exception)
        {
            Trace.TraceWarning("无法移动桌宠。{0}", exception.Message);
            FinishPetDrag(savePosition: true);
            return;
        }

        drag.LastPosition = target;
        if (!drag.HasMoved)
        {
            drag.HasMoved = true;
            if (_petRestState != PetRestState.Awake)
                RestartAutoSleep();
            HandoverStage.Stop();
            ShowRestingCat();
            RestingCat.SetDragPose(true);
        }
    }

    private void ReleasePetDrag(object sender, MouseButtonEventArgs e)
    {
        if (_petDrag is null)
            return;

        if (RawInputSource.TryGetCursorPosition(out Point cursor))
            MovePetDrag(cursor);
        FinishPetDrag(savePosition: true);
        e.Handled = true;
    }

    private void LosePetDrag(object sender, MouseEventArgs e)
    {
        if (!IsMouseCaptured)
            FinishPetDrag(savePosition: true);
    }

    private void FinishPetDrag(bool savePosition)
    {
        if (_petDrag is not { } drag)
            return;

        // 释放捕获会触发 LostMouseCapture，先清状态避免重复收尾或保存。
        _petDrag = null;
        _lastPetInput = Stopwatch.GetTimestamp();
        if (IsMouseCaptured)
            ReleaseMouseCapture();

        if (drag.HasMoved)
            RestingCat.SetDragPose(false);
        if (savePosition && drag.LastPosition != drag.Start && ReferenceEquals(drag.Layout, _displayLayout))
            SavePosition(drag.Handle);
    }

    private sealed class PetDrag(nint handle, DisplayLayout? layout, ScreenPoint start, Point cursor,
        double horizontalThreshold, double verticalThreshold)
    {
        public nint Handle { get; } = handle;
        public DisplayLayout? Layout { get; } = layout;
        public ScreenPoint Start { get; } = start;
        public Point Cursor { get; } = cursor;
        public double HorizontalThreshold { get; } = horizontalThreshold;
        public double VerticalThreshold { get; } = verticalThreshold;
        public ScreenPoint LastPosition { get; set; } = start;
        public bool HasMoved { get; set; }
    }
}

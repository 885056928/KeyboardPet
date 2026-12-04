using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace KeyboardPet;

public sealed class KeyboardPreview : FrameworkElement
{
    public KeyboardPreview()
    {
        // Pause 可能没有松键包，给它短暂的亮灯反馈，避免一直亮着。
        _pauseTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(140)
        };
        _pauseTimer.Tick += EndPauseFeedback;
    }

    private static readonly Brush CaseFace = MakeBrush("#514862");
    private static readonly Brush CaseEdge = MakeBrush("#28243D");
    private static readonly Brush KeyEdge = MakeBrush("#3A334E");
    private static readonly Brush KeyFace = MakeBrush("#A2A0BC");
    private static readonly Brush ModifierFace = MakeBrush("#D1B8D4");
    private static readonly Brush PressedFace = MakeBrush("#FFCC78");
    private static readonly Brush PressedEdge = MakeBrush("#9B5F45");
    private static readonly Brush Legend = MakeBrush("#241D33");
    private static readonly Typeface KeyTypeface = new("Segoe UI");

    private readonly Dictionary<ushort, HashSet<nint>> _pressedKeys = new();
    private readonly DispatcherTimer _pauseTimer;
    private KeyboardLayoutKind _layout = KeyboardLayoutMap.Default;

    internal KeyboardLayoutKind Layout
    {
        get => _layout;
        set
        {
            if (_layout == value)
                return;

            _layout = value;
            InvalidateVisual();
        }
    }

    internal void SetKeyPressed(nint device, ushort scanCode, bool pressed)
    {
        if (scanCode == 0)
            return;

        if (!pressed)
        {
            if (_pressedKeys.TryGetValue(scanCode, out var holders) && holders.Remove(device) && holders.Count == 0)
            {
                _pressedKeys.Remove(scanCode);
                InvalidateVisual();
            }

            return;
        }

        // 同一个键可能由多把键盘同时按住，也可能发来重复按下消息。
        if (_pressedKeys.TryGetValue(scanCode, out var devices))
            devices.Add(device);
        else
        {
            _pressedKeys.Add(scanCode, [device]);
            InvalidateVisual();
        }

        if (scanCode == KeyStroke.PauseScanCode)
        {
            _pauseTimer.Stop();
            _pauseTimer.Start();
        }
    }

    internal void ReleaseDevice(nint device)
    {
        bool changed = false;
        foreach (var (scanCode, devices) in _pressedKeys.ToArray())
        {
            if (devices.Remove(device) && devices.Count == 0)
            {
                _pressedKeys.Remove(scanCode);
                changed = true;
            }
        }

        if (changed)
            InvalidateVisual();
    }

    internal void ClearPressedKeys()
    {
        _pauseTimer.Stop();
        if (_pressedKeys.Count == 0)
            return;

        _pressedKeys.Clear();
        InvalidateVisual();
    }

    private void EndPauseFeedback(object? sender, EventArgs e)
    {
        _pauseTimer.Stop();
        if (_pressedKeys.Remove(KeyStroke.PauseScanCode))
            InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        const double frame = 5;
        if (ActualWidth <= frame * 2 || ActualHeight <= frame * 2)
            return;

        IReadOnlyList<KeyboardKeyCap> keys = KeyboardLayoutMap.GetKeys(Layout);
        double unitWidth = (ActualWidth - frame * 2) / KeyboardLayoutMap.FullWidth;
        double unitHeight = (ActualHeight - frame * 2) / KeyboardLayoutMap.Height;
        // 共用相同键距，让紧凑布局的机身自然变窄，并仍对准桌宠中央。
        double keysWidth = keys.Max(key => key.X + key.Width) * unitWidth;
        double keyStart = (ActualWidth - keysWidth) / 2;
        var outline = new Rect(keyStart - frame, 1, keysWidth + frame * 2, ActualHeight - 2);
        drawingContext.DrawRoundedRectangle(CaseEdge, null, outline, 6.5, 6.5);
        outline.Inflate(-1.4, -1.4);
        drawingContext.DrawRoundedRectangle(CaseFace, null, outline, 5.2, 5.2);

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach (KeyboardKeyCap key in keys)
        {
            double capWidth = key.Width * unitWidth - 0.85;
            double capHeight = key.Height * unitHeight - 0.85;
            if (capWidth < 1.5 || capHeight < 1.5)
                continue;

            bool pressed = _pressedKeys.ContainsKey(key.ScanCode);
            var cap = new Rect(keyStart + key.X * unitWidth, frame + key.Y * unitHeight, capWidth, capHeight);
            drawingContext.DrawRoundedRectangle(pressed ? PressedEdge : KeyEdge, null, cap, 1.2, 1.2);
            cap.Width -= 0.65;
            cap.Height -= 1.05;
            Brush face = pressed ? PressedFace : key.Accent ? ModifierFace : KeyFace;
            drawingContext.DrawRoundedRectangle(face, null, cap, 0.95, 0.95);

            double fontSize = Math.Min(5.4, (cap.Width - 0.6) / Math.Max(1, key.Label.Length * 0.56));
            if (fontSize < 2.4)
                continue;

            var legend = new FormattedText(key.Label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                KeyTypeface, fontSize, Legend, dpi);
            drawingContext.DrawText(legend, new Point(cap.X + (cap.Width - legend.Width) / 2,
                cap.Y + (cap.Height - legend.Height) / 2));
        }
    }

    private static Brush MakeBrush(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}

using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace KeyboardPet;

public sealed class KeyboardPreview : FrameworkElement
{
    private static readonly Brush CaseFace = MakeBrush("#514862");
    private static readonly Brush CaseEdge = MakeBrush("#28243D");
    private static readonly Brush KeyEdge = MakeBrush("#3A334E");
    private static readonly Brush KeyFace = MakeBrush("#A2A0BC");
    private static readonly Brush ModifierFace = MakeBrush("#D1B8D4");
    private static readonly Brush Legend = MakeBrush("#241D33");
    private static readonly Typeface KeyTypeface = new("Segoe UI");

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

            var cap = new Rect(keyStart + key.X * unitWidth, frame + key.Y * unitHeight, capWidth, capHeight);
            drawingContext.DrawRoundedRectangle(KeyEdge, null, cap, 1.2, 1.2);
            cap.Width -= 0.65;
            cap.Height -= 1.05;
            drawingContext.DrawRoundedRectangle(key.Accent ? ModifierFace : KeyFace, null, cap, 0.95, 0.95);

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

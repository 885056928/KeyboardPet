using System.Windows;
using System.Windows.Controls;

namespace KeyboardPet;

public partial class CatFigure : UserControl
{
    public CatFigure()
    {
        InitializeComponent();
    }

    internal void ShowHandoverPaws() => HandoverPaws.Visibility = Visibility.Visible;

    internal void SetPose(double x, double scale, double tilt, bool mirror, double stride, double gaze)
    {
        int direction = mirror ? 1 : -1;
        FigureOffset.X = x;
        FigureOffset.Y = -Math.Abs(stride) * 4;
        FigureScale.ScaleX = scale * direction;
        FigureScale.ScaleY = scale;
        FigureTilt.Angle = tilt;
        EyeOffset.X = gaze * direction;
        LeftStep.Y = -Math.Max(0, stride) * 8;
        RightStep.Y = Math.Min(0, stride) * 8;
    }
}

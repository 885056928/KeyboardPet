using System.Globalization;
using System.Windows;

namespace KeyboardPet;

public partial class RotationIntervalDialog : Window
{
    public RotationIntervalDialog(int minutes)
    {
        InitializeComponent();
        Minutes = minutes;
        MinutesInput.Text = minutes.ToString(CultureInfo.CurrentCulture);
    }

    public int Minutes { get; private set; }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        MinutesInput.Focus();
        MinutesInput.SelectAll();
    }

    private void ConfirmInterval(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(MinutesInput.Text, out int minutes) || !DesktopSettings.IsValidRotationInterval(minutes))
        {
            IntervalError.Visibility = Visibility.Visible;
            MinutesInput.Focus();
            return;
        }

        Minutes = minutes;
        DialogResult = true;
    }
}

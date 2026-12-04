using System.ComponentModel;
using System.Windows;

namespace KeyboardPet;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            MainWindow = new MainWindow();
            MainWindow.Show();
        }
        catch (Win32Exception exception)
        {
            MessageBox.Show($"无法注册后台键鼠输入。\n{exception.Message}",
                "键盘助手", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}

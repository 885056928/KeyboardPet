using System.Drawing;
using System.Windows.Forms;

namespace KeyboardPet;

internal sealed class TrayMenu : IDisposable
{
    public TrayMenu(MainWindow window)
    {
        _window = window;

        var clickThrough = new ToolStripMenuItem("鼠标穿透") { Checked = window.IsClickThroughEnabled };
        clickThrough.Click += (_, _) =>
        {
            window.ToggleClickThrough();
            clickThrough.Checked = window.IsClickThroughEnabled;
        };

        var topmost = new ToolStripMenuItem("始终置顶") { Checked = window.Topmost };
        topmost.Click += (_, _) =>
        {
            window.ToggleTopmost();
            topmost.Checked = window.Topmost;
        };

        var realityMirror = new ToolStripMenuItem("现实镜像") { Checked = window.IsRealityMirrorEnabled };
        realityMirror.Click += (_, _) =>
        {
            window.ToggleRealityMirror();
            realityMirror.Checked = window.IsRealityMirrorEnabled;
        };

        _privacyMode = new ToolStripMenuItem("隐私模式");
        _privacyMode.Click += (_, _) => window.TogglePrivacyMode();
        RefreshPrivacyOptions();

        _inputSyncPaused = new ToolStripMenuItem("暂停键鼠同步");
        _inputSyncPaused.Click += (_, _) => window.ToggleInputSyncPause();
        var editHotkeys = new ToolStripMenuItem("快捷键设置");
        editHotkeys.Click += (_, _) => window.EditHotkeys();
        RefreshInputSyncOptions();

        var catColors = new ToolStripMenuItem("猫咪配色");
        foreach (CatPalette palette in CatPalette.Available)
        {
            var item = new ToolStripMenuItem(palette.Name);
            item.Click += (_, _) => window.SelectCatColor(palette);
            _catColors.Add(palette.Id, item);
            catColors.DropDownItems.Add(item);
        }

        _autoRotation = new ToolStripMenuItem("自动换班");
        _autoRotation.Click += (_, _) => window.ToggleAutoRotation();

        _handoverAnimation = new ToolStripMenuItem("交接动画");
        _handoverAnimation.Click += (_, _) => window.ToggleHandoverAnimation();

        _rotationInterval = new ToolStripMenuItem();
        foreach (int minutes in RotationPresets)
        {
            var item = new ToolStripMenuItem($"{minutes} 分钟");
            item.Click += (_, _) => window.SetRotationInterval(minutes);
            _intervals.Add(minutes, item);
            _rotationInterval.DropDownItems.Add(item);
        }
        _customInterval = new ToolStripMenuItem("自定义…");
        _customInterval.Click += (_, _) => window.EditRotationInterval();
        _rotationInterval.DropDownItems.AddRange([new ToolStripSeparator(), _customInterval]);
        RefreshCatOptions();

        _autoSleep = new ToolStripMenuItem("自动睡觉");
        _autoSleep.Click += (_, _) => window.ToggleAutoSleep();

        _sleepInterval = new ToolStripMenuItem();
        foreach (int minutes in SleepPresets)
        {
            var item = new ToolStripMenuItem($"{minutes} 分钟");
            item.Click += (_, _) => window.SetSleepInterval(minutes);
            _sleepIntervals.Add(minutes, item);
            _sleepInterval.DropDownItems.Add(item);
        }
        _customSleepInterval = new ToolStripMenuItem("自定义…");
        _customSleepInterval.Click += (_, _) => window.EditSleepInterval();
        _sleepInterval.DropDownItems.AddRange([new ToolStripSeparator(), _customSleepInterval]);
        RefreshSleepOptions();

        var exit = new ToolStripMenuItem("退出桌宠");
        exit.Click += (_, _) => window.Close();

        _menu = new ContextMenuStrip();
        _menu.Items.AddRange([clickThrough, topmost, realityMirror, CreateKeyboardLayoutMenu(), _privacyMode, _inputSyncPaused, editHotkeys,
            CreateStreamBackgroundMenu(), new ToolStripSeparator(),
            catColors, _autoRotation, _rotationInterval, _handoverAnimation,
            new ToolStripSeparator(), _autoSleep, _sleepInterval, new ToolStripSeparator(), exit]);
        _menu.Opening += (_, _) =>
        {
            clickThrough.Checked = window.IsClickThroughEnabled;
            topmost.Checked = window.Topmost;
            realityMirror.Checked = window.IsRealityMirrorEnabled;
            RefreshPrivacyOptions();
            RefreshInputSyncOptions();
            RefreshCatOptions();
            RefreshSleepOptions();
        };

        // 托盘独立于桌宠窗口，整窗穿透时仍能通过托盘恢复交互。
        var iconUri = new Uri("/KeyboardPet;component/Assets/KeyboardPet.ico", UriKind.Relative);
        using var iconStream = System.Windows.Application.GetResourceStream(iconUri).Stream;
        _trayImage = new Icon(iconStream, SystemInformation.SmallIconSize);
        _icon = new NotifyIcon
        {
            Text = "键盘助手",
            Icon = _trayImage,
            ContextMenuStrip = _menu,
            Visible = true
        };
    }

    private static readonly int[] RotationPresets = [1, 5, 15, 30, 60, 120];
    private static readonly int[] SleepPresets = [1, 3, 5, 10, 15, 30];

    private readonly MainWindow _window;
    private readonly Dictionary<string, ToolStripMenuItem> _catColors = new();
    private readonly Dictionary<int, ToolStripMenuItem> _intervals = new();
    private readonly Dictionary<int, ToolStripMenuItem> _sleepIntervals = new();
    private readonly ToolStripMenuItem _autoRotation;
    private readonly ToolStripMenuItem _handoverAnimation;
    private readonly ToolStripMenuItem _rotationInterval;
    private readonly ToolStripMenuItem _customInterval;
    private readonly ToolStripMenuItem _autoSleep;
    private readonly ToolStripMenuItem _sleepInterval;
    private readonly ToolStripMenuItem _customSleepInterval;
    private readonly ToolStripMenuItem _privacyMode;
    private readonly ToolStripMenuItem _inputSyncPaused;
    private readonly ContextMenuStrip _menu;
    private readonly NotifyIcon _icon;
    private readonly Icon _trayImage;

    public void RefreshPrivacyOptions()
    {
        _privacyMode.Checked = _window.IsPrivacyModeEnabled;
        _privacyMode.ShortcutKeyDisplayString = GetHotkeyDisplay(_window.PrivacyHotkey, _window.IsPrivacyHotkeyRegistered);
    }

    public void RefreshInputSyncOptions()
    {
        _inputSyncPaused.Checked = _window.IsInputSyncPaused;
        _inputSyncPaused.ShortcutKeyDisplayString = GetHotkeyDisplay(_window.PauseHotkey, _window.IsPauseHotkeyRegistered);
    }

    private static string GetHotkeyDisplay(HotkeyBinding hotkey, bool registered)
    {
        string gesture = hotkey.Gesture.ToString();
        if (!hotkey.Enabled)
            return $"{gesture}（已禁用）";

        return registered ? gesture : $"{gesture}（未启用）";
    }

    public void RefreshCatOptions()
    {
        foreach (var (id, item) in _catColors)
            item.Checked = id == _window.CurrentCatColor;

        int minutes = _window.RotationMinutes;
        foreach (var (preset, item) in _intervals)
            item.Checked = preset == minutes;

        _autoRotation.Checked = _window.IsAutoRotationEnabled;
        _handoverAnimation.Checked = _window.IsHandoverAnimationEnabled;
        _rotationInterval.Text = $"轮换间隔（{minutes} 分钟）";
        _customInterval.Checked = !_intervals.ContainsKey(minutes);
    }

    public void RefreshSleepOptions()
    {
        int minutes = _window.SleepMinutes;
        foreach (var (preset, item) in _sleepIntervals)
            item.Checked = preset == minutes;

        _autoSleep.Checked = _window.IsAutoSleepEnabled;
        _sleepInterval.Text = $"睡觉等待时间（{minutes} 分钟）";
        _customSleepInterval.Checked = !_sleepIntervals.ContainsKey(minutes);
    }

    private ToolStripMenuItem CreateKeyboardLayoutMenu()
    {
        var menu = new ToolStripMenuItem("键盘布局");
        (KeyboardLayoutKind Layout, ToolStripMenuItem Item)[] options =
        [
            (KeyboardLayoutKind.Tenkeyless87, new ToolStripMenuItem("87 键（无数字区）")),
            (KeyboardLayoutKind.Compact98, new ToolStripMenuItem("98 键（紧凑）")),
            (KeyboardLayoutKind.Full104, new ToolStripMenuItem("104 键（全尺寸）")),
            (KeyboardLayoutKind.Full108, new ToolStripMenuItem("108 键（含多媒体键）"))
        ];

        foreach (var (layout, item) in options)
        {
            item.Click += (_, _) =>
            {
                _window.SetKeyboardLayout(layout);
                RefreshChecks();
            };
            menu.DropDownItems.Add(item);
        }

        menu.DropDownOpening += (_, _) => RefreshChecks();
        RefreshChecks();
        return menu;

        void RefreshChecks()
        {
            foreach (var (layout, item) in options)
                item.Checked = layout == _window.CurrentKeyboardLayout;
        }
    }

    private ToolStripMenuItem CreateStreamBackgroundMenu()
    {
        var menu = new ToolStripMenuItem("直播背景");
        (StreamBackgroundMode Mode, ToolStripMenuItem Item)[] options =
        [
            (StreamBackgroundMode.Transparent, new ToolStripMenuItem("透明")),
            (StreamBackgroundMode.Green, new ToolStripMenuItem("绿幕")),
            (StreamBackgroundMode.Blue, new ToolStripMenuItem("蓝幕")),
            (StreamBackgroundMode.Magenta, new ToolStripMenuItem("洋红"))
        ];

        foreach (var (mode, item) in options)
        {
            item.Click += (_, _) =>
            {
                _window.SetStreamBackground(mode);
                RefreshChecks();
            };
            menu.DropDownItems.Add(item);
        }

        menu.DropDownOpening += (_, _) => RefreshChecks();
        RefreshChecks();
        return menu;

        void RefreshChecks()
        {
            foreach (var (mode, item) in options)
                item.Checked = mode == _window.CurrentStreamBackground;
        }
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _trayImage.Dispose();
        _menu.Dispose();
    }
}

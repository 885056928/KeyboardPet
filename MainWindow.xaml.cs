using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace KeyboardPet;

internal enum StreamBackgroundMode
{
    Transparent,
    Green,
    Blue,
    Magenta
}

public partial class MainWindow : Window
{
    public MainWindow() : this(new DesktopSettingsStore())
    {
    }

    internal MainWindow(DesktopSettingsStore settingsStore) : this(settingsStore, DisplayLayout.Capture)
    {
    }

    internal MainWindow(DesktopSettingsStore settingsStore, Func<DisplayLayout> readDisplayLayout)
    {
        InitializeComponent();

        _settingsStore = settingsStore;
        _readDisplayLayout = readDisplayLayout;
        _settings = settingsStore.Load();
        CatPalette palette = CatPalette.Find(_settings.CatColor);
        if (!DesktopSettings.IsValidInterval(_settings.RotationMinutes))
            _settings = _settings with { RotationMinutes = DesktopSettings.DefaultRotationMinutes };
        if (!DesktopSettings.IsValidInterval(_settings.SleepMinutes))
            _settings = _settings with { SleepMinutes = DesktopSettings.DefaultSleepMinutes };
        if (!_settings.PauseSyncHotkey.IsValid())
            _settings = _settings with { PauseSyncHotkey = DesktopSettings.DefaultPauseSyncHotkey };
        if (!_settings.PrivacyHotkey.IsValid())
            _settings = _settings with { PrivacyHotkey = DesktopSettings.DefaultPrivacyHotkey };
        if (!Enum.IsDefined(_settings.KeyboardLayout))
            _settings = _settings with { KeyboardLayout = KeyboardLayoutMap.Default };

        KeyboardArtwork.Layout = _settings.KeyboardLayout;
        _hoverTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = HoverDelay };
        _hoverTimer.Tick += OnPetHoverDelayElapsed;
        _sleepTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromSeconds(1) };
        _sleepTimer.Tick += CheckPetIdle;
        _rotationTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
        _rotationTimer.Tick += RotateCat;
        ApplyCatPalette(palette);
        Topmost = _settings.Topmost;
        ApplyRealityMirror();
        ResetKeyboardFeedback();

        Rect workArea = SystemParameters.WorkArea;
        Left = Math.Max(workArea.Left, workArea.Right - Width - 18);
        Top = Math.Max(workArea.Top, workArea.Bottom - Height - 18);
    }

    private const double MouseTravelX = 26;
    private const double MouseTravelY = 14;
    private const double MouseSensitivity = 0.24;
    private const int WmDisplayChange = 0x007E;
    private const int WmDeviceChange = 0x0219;
    private const int DeviceNodesChanged = 0x0007;
    private const int FirstPauseHotkeyId = 1;
    private const int FirstPrivacyHotkeyId = 2;
    private const int HotkeyProbeId = 0xBFFF;

    private static readonly TimeSpan BubbleHold = TimeSpan.FromMilliseconds(280);
    private static readonly TimeSpan BubbleDuration = TimeSpan.FromMilliseconds(640);

    private readonly DesktopSettingsStore _settingsStore;
    private readonly Func<DisplayLayout> _readDisplayLayout;
    private readonly DispatcherTimer _rotationTimer;
    private DesktopSettings _settings;
    private DisplayLayout? _displayLayout;
    private HwndSource? _windowSource;
    private DispatcherOperation? _pendingDisplayRefresh;
    private RawInputSource? _input;
    private GlobalHotkey? _pauseHotkey;
    private GlobalHotkey? _privacyHotkey;
    private HotkeyDialog? _hotkeyDialog;
    private TrayMenu? _trayMenu;
    private Point? _previousCursor;
    private Vector _mouseTarget;
    private TimeSpan? _lastFrame;
    private bool _isRendering;

    internal bool IsClickThroughEnabled { get; private set; }

    internal bool IsRealityMirrorEnabled => _settings.RealityMirror;

    internal bool IsPrivacyModeEnabled => _settings.PrivacyMode;

    internal bool IsInputSyncPaused => _settings.InputSyncPaused;

    internal KeyboardLayoutKind CurrentKeyboardLayout => _settings.KeyboardLayout;

    internal HotkeyBinding PauseHotkey => new(_settings.PauseSyncHotkey, _settings.PauseSyncHotkeyEnabled);

    internal bool IsPauseHotkeyRegistered => _pauseHotkey is not null;

    internal HotkeyBinding PrivacyHotkey => new(_settings.PrivacyHotkey, _settings.PrivacyHotkeyEnabled);

    internal bool IsPrivacyHotkeyRegistered => _privacyHotkey is not null;

    internal StreamBackgroundMode CurrentStreamBackground { get; private set; }

    internal string CurrentCatColor => _settings.CatColor;

    internal bool IsAutoRotationEnabled => _settings.AutoRotation;

    internal bool IsHandoverAnimationEnabled => _settings.HandoverAnimation;

    internal int RotationMinutes => _settings.RotationMinutes;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var source = (HwndSource)PresentationSource.FromVisual(this)!;
        _windowSource = source;
        source.AddHook(OnWindowMessage);
        RefreshDisplayLayout(source.Handle, beforeShow: true);
        RestoreClickThrough(source.Handle);

        if (!IsInputSyncPaused && RawInputSource.TryGetCursorPosition(out Point position))
            _previousCursor = position;

        _input = new RawInputSource(source, () => IsInputSyncPaused, () => IsPrivacyModeEnabled,
            () => _hotkeyDialog?.IsRecording == true, TryRecordUnavailableHotkey, OnKeyPressed,
            KeyboardArtwork.SetKeyPressed, KeyboardArtwork.ReleaseDevice, OnMouseActivity, AllowAwakePetFeedback);
        _pauseHotkey = RegisterSavedHotkey(source, FirstPauseHotkeyId, PauseHotkey);
        // 旧版本可能已经把暂停设成隐私模式的默认组合，升级时保留暂停快捷键的优先权。
        if (!PauseHotkey.Enabled || PrivacyHotkey.Gesture != PauseHotkey.Gesture)
            _privacyHotkey = RegisterSavedHotkey(source, FirstPrivacyHotkeyId, PrivacyHotkey);

        _trayMenu = new TrayMenu(this);
        RestartRotation();
        RestartAutoSleep();
    }

    protected override void OnClosed(EventArgs e)
    {
        FinishPetDrag(savePosition: false);
        ResetPetHover();
        _hoverTimer.Tick -= OnPetHoverDelayElapsed;
        _sleepTimer.Stop();
        _sleepTimer.Tick -= CheckPetIdle;
        ClearPetRestPose();
        _rotationTimer.Stop();
        _rotationTimer.Tick -= RotateCat;
        _pendingDisplayRefresh?.Abort();
        if (_windowSource is { IsDisposed: false })
            _windowSource.RemoveHook(OnWindowMessage);

        _pauseHotkey?.Dispose();
        _privacyHotkey?.Dispose();
        StopMouseAnimation();
        KeyboardArtwork.ClearPressedKeys();
        HandoverStage.Stop();
        _trayMenu?.Dispose();
        _input?.Dispose();
        base.OnClosed(e);
    }

    internal void ToggleClickThrough()
    {
        bool enabled = !IsClickThroughEnabled;
        try
        {
            WindowInputStyle.SetClickThrough(new WindowInteropHelper(this).Handle, enabled);
            IsClickThroughEnabled = enabled;
            _settings = _settings with { ClickThrough = enabled };
        }
        catch (Win32Exception exception)
        {
            MessageBox.Show($"无法切换鼠标穿透。\n{exception.Message}",
                "键盘助手", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (enabled)
            FinishPetDrag(savePosition: true);
        ResetPetHover();
        ObservePetHoverAtCursor();
        SaveSettings();
    }

    internal void ToggleTopmost()
    {
        Topmost = !Topmost;
        _settings = _settings with { Topmost = Topmost };
        SaveSettings();
    }

    internal void ToggleRealityMirror()
    {
        _settings = _settings with { RealityMirror = !IsRealityMirrorEnabled };
        ApplyRealityMirror();
        ResetPetHover();
        ObservePetHoverAtCursor();
        SaveSettings();
    }

    internal void TogglePrivacyMode()
    {
        _settings = _settings with { PrivacyMode = !IsPrivacyModeEnabled };
        ResetKeyboardFeedback();
        _trayMenu?.RefreshPrivacyOptions();
        SaveSettings();
    }

    internal void ToggleInputSyncPause()
    {
        _settings = _settings with { InputSyncPaused = !IsInputSyncPaused };
        RestartAutoSleep();
        ResetKeyboardFeedback();

        if (IsInputSyncPaused)
        {
            ResetMouseFeedback();
            ResetPetHover();
        }
        else if (RawInputSource.TryGetCursorPosition(out Point current))
        {
            // 从当前光标位置重新计算位移，避免小鼠标补走暂停期间的移动。
            _previousCursor = current;
            ObservePetHover(current);
        }

        _trayMenu?.RefreshInputSyncOptions();
        SaveSettings();
    }

    internal void EditHotkeys()
    {
        // 托盘菜单先收起，设置窗口再取得键盘焦点。
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (_windowSource is not { IsDisposed: false } || _hotkeyDialog is not null)
                return;

            var dialog = new HotkeyDialog(PauseHotkey, PrivacyHotkey, CheckHotkeyAvailability, TrySetHotkeys) { Owner = this };
            _hotkeyDialog = dialog;
            try
            {
                dialog.ShowDialog();
            }
            finally
            {
                _hotkeyDialog = null;
            }
        });
    }

    private bool TryRecordUnavailableHotkey(ushort virtualKey) =>
        _hotkeyDialog?.TryRecordUnavailableHotkey(virtualKey) == true;

    private GlobalHotkey? FindRegisteredHotkey(HotkeyGesture gesture)
    {
        if (gesture == PauseHotkey.Gesture && _pauseHotkey is { } pause)
            return pause;
        if (gesture == PrivacyHotkey.Gesture && _privacyHotkey is { } privacy)
            return privacy;

        return null;
    }

    private string? CheckHotkeyAvailability(HotkeyGesture gesture)
    {
        // 当前注册可以在保存时移交给另一项，无需为预检释放或重复注册。
        if (FindRegisteredHotkey(gesture) is not null)
            return null;
        if (_windowSource is not { IsDisposed: false } source)
            return "无法检查快捷键，桌宠窗口已关闭。";

        try
        {
            // 临时标识只用于探测。实际快捷键使用各自的标识，收到探测消息也不会切换状态。
            using var probe = new GlobalHotkey(source, HotkeyProbeId, gesture);
            return null;
        }
        catch (Win32Exception exception)
        {
            return exception.NativeErrorCode == GlobalHotkey.AlreadyRegistered
                ? "此组合已被 Windows 或其他程序占用，请更换组合。"
                : $"Windows 无法注册此组合。{exception.Message}";
        }
    }

    private static GlobalHotkey? RegisterSavedHotkey(HwndSource source, int id, HotkeyBinding hotkey)
    {
        if (!hotkey.Enabled)
            return null;

        try
        {
            return new GlobalHotkey(source, id, hotkey.Gesture);
        }
        catch (Win32Exception exception)
        {
            Trace.TraceWarning("无法注册全局快捷键 {0}。{1}", hotkey.Gesture, exception.Message);
            return null;
        }
    }

    private string? TrySetHotkeys(HotkeyBinding pause, HotkeyBinding privacy)
    {
        const string invalidHotkey = "请选择 Ctrl 或 Alt，并选一个字母、数字或 F1–F11。";
        // 禁用时若表单留有未完成的组合，保留上一组有效组合供下次启用。
        if (!pause.Gesture.IsValid())
        {
            if (pause.Enabled)
                return "「暂停键鼠同步」" + invalidHotkey;
            pause = pause with { Gesture = PauseHotkey.Gesture };
        }
        if (!privacy.Gesture.IsValid())
        {
            if (privacy.Enabled)
                return "「隐私模式」" + invalidHotkey;
            privacy = privacy with { Gesture = PrivacyHotkey.Gesture };
        }
        if (pause.Enabled && privacy.Enabled && pause.Gesture == privacy.Gesture)
            return $"「暂停键鼠同步」和「隐私模式」的快捷键相同（{pause.Gesture}），请选择不同的组合。";
        if (_windowSource is not { IsDisposed: false } source)
            return "桌宠窗口已关闭。";
        if (pause == PauseHotkey && privacy == PrivacyHotkey
            && pause.Enabled == IsPauseHotkeyRegistered && privacy.Enabled == IsPrivacyHotkeyRegistered)
            return null;

        var staged = new List<GlobalHotkey>(2);
        int nextId = FirstPauseHotkeyId;
        GlobalHotkey? pauseRegistration;
        GlobalHotkey? privacyRegistration;
        HotkeyGesture registering = pause.Gesture;
        DesktopSettings updated = _settings with
        {
            PauseSyncHotkey = pause.Gesture,
            PauseSyncHotkeyEnabled = pause.Enabled,
            PrivacyHotkey = privacy.Gesture,
            PrivacyHotkeyEnabled = privacy.Enabled
        };
        try
        {
            pauseRegistration = PrepareRegistration(pause);
            registering = privacy.Gesture;
            privacyRegistration = PrepareRegistration(privacy);
            _settingsStore.Save(updated);
            staged.Clear();
        }
        catch (Win32Exception exception)
        {
            return exception.NativeErrorCode == GlobalHotkey.AlreadyRegistered
                ? $"快捷键 {registering} 已被占用，请选择其他组合。"
                : $"无法注册快捷键 {registering}。{exception.Message}";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"无法保存快捷键。{exception.Message}";
        }
        finally
        {
            // 任一项注册或保存失败，只撤销本次新增的注册。
            foreach (GlobalHotkey registration in staged)
                registration.Dispose();
        }

        if (_pauseHotkey != pauseRegistration && _pauseHotkey != privacyRegistration)
            _pauseHotkey?.Dispose();
        if (_privacyHotkey != pauseRegistration && _privacyHotkey != privacyRegistration)
            _privacyHotkey?.Dispose();
        _pauseHotkey = pauseRegistration;
        _privacyHotkey = privacyRegistration;
        _settings = updated;
        _trayMenu?.RefreshInputSyncOptions();
        _trayMenu?.RefreshPrivacyOptions();
        return null;

        GlobalHotkey? PrepareRegistration(HotkeyBinding hotkey)
        {
            if (!hotkey.Enabled)
                return null;

            // 按组合复用已注册的热键，这样两项对调时也能一起保存。
            if (FindRegisteredHotkey(hotkey.Gesture) is { } registered)
                return registered;

            while (nextId == _pauseHotkey?.Id || nextId == _privacyHotkey?.Id)
                nextId++;

            var registration = new GlobalHotkey(source, nextId++, hotkey.Gesture);
            staged.Add(registration);
            return registration;
        }
    }

    private void ResetKeyboardFeedback()
    {
        KeyboardArtwork.ClearPressedKeys();
        LeftPaw.BeginAnimation(TranslateTransform.YProperty, null);
        RightPaw.BeginAnimation(TranslateTransform.YProperty, null);

        // 切换时同步清除还在播放的键名和单侧动作，防止旧输入留在直播画面里。
        Visibility visibility = IsPrivacyModeEnabled || IsInputSyncPaused
            ? Visibility.Collapsed
            : Visibility.Visible;
        ClearKeyBubble(LeftKeyBubble, visibility);
        ClearKeyBubble(RightKeyBubble, visibility);
    }

    internal void SetKeyboardLayout(KeyboardLayoutKind layout)
    {
        if (layout == CurrentKeyboardLayout)
            return;

        _settings = _settings with { KeyboardLayout = layout };
        KeyboardArtwork.Layout = layout;
        SaveSettings();
    }

    internal void SetStreamBackground(StreamBackgroundMode mode)
    {
        // 保留分层窗口和原来的鼠标穿透样式。直播背景只在当前运行期间生效。
        Background = mode switch
        {
            StreamBackgroundMode.Transparent => Brushes.Transparent,
            StreamBackgroundMode.Green => Brushes.Lime,
            StreamBackgroundMode.Blue => Brushes.Blue,
            StreamBackgroundMode.Magenta => Brushes.Magenta,
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
        CurrentStreamBackground = mode;
    }

    internal void SelectCatColor(CatPalette palette)
    {
        ApplyCatPalette(palette, animate: true);
        RestartRotation();
        SaveSettings();
    }

    internal void ToggleAutoRotation()
    {
        _settings = _settings with { AutoRotation = !IsAutoRotationEnabled };
        RestartRotation();
        _trayMenu?.RefreshCatOptions();
        SaveSettings();
    }

    internal void ToggleHandoverAnimation()
    {
        _settings = _settings with { HandoverAnimation = !IsHandoverAnimationEnabled };
        if (!IsHandoverAnimationEnabled)
        {
            HandoverStage.Stop();
            ShowRestingCat();
        }

        _trayMenu?.RefreshCatOptions();
        SaveSettings();
    }

    internal void SetRotationInterval(int minutes)
    {
        if (!DesktopSettings.IsValidInterval(minutes))
            return;

        _settings = _settings with { RotationMinutes = minutes };
        RestartRotation();
        _trayMenu?.RefreshCatOptions();
        SaveSettings();
    }

    internal void EditRotationInterval() => EditCatInterval("轮换间隔", RotationMinutes, SetRotationInterval);

    private void EditCatInterval(string title, int minutes, Action<int> applyMinutes)
    {
        // 等托盘子菜单收起后再打开输入窗口，避免托盘菜单继续占用键盘焦点。
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (_windowSource is not { IsDisposed: false } || OwnedWindows.OfType<RotationIntervalDialog>().Any())
                return;

            var dialog = new RotationIntervalDialog(minutes, title) { Owner = this };
            if (dialog.ShowDialog() == true)
                applyMinutes(dialog.Minutes);
        });
    }

    private void RestartRotation()
    {
        // 手动换猫或调整间隔后，从完整的新间隔开始计时。
        _rotationTimer.Stop();
        _rotationTimer.Interval = TimeSpan.FromMinutes(RotationMinutes);
        if (IsAutoRotationEnabled)
            _rotationTimer.Start();
    }

    private void RotateCat(object? sender, EventArgs e)
    {
        ApplyCatPalette(CatPalette.Next(CurrentCatColor), animate: true);
        SaveSettings(showError: false);
    }

    private void ApplyCatPalette(CatPalette palette, bool animate = false)
    {
        CatPalette previous = CatPalette.Find(CurrentCatColor);
        _settings = _settings with { CatColor = palette.Id };
        palette.Apply(Resources);

        // 睡觉和伸懒腰时直接更新猫咪配色，避免交接舞台把当前动作换掉。
        if (animate && IsVisible && IsHandoverAnimationEnabled && previous.Id != palette.Id
            && _petDrag?.HasMoved != true && _petRestState == PetRestState.Awake)
        {
            ResetPetHover();
            RestingCat.Visibility = Visibility.Hidden;
            RestingPaws.Visibility = Visibility.Hidden;
            HandoverStage.Play(previous, palette, ShowRestingCat);
        }

        _trayMenu?.RefreshCatOptions();
    }

    private void ShowRestingCat()
    {
        RestingCat.Visibility = Visibility.Visible;
        RestingPaws.Visibility = Visibility.Visible;
        ObservePetHoverAtCursor();
    }

    private void ApplyRealityMirror()
    {
        const double bubbleSpacing = 100;

        bool mirror = IsRealityMirrorEnabled;
        PetArtworkMirror.ScaleX = mirror ? 1 : -1;
        HandoverStage.SetMirror(mirror);

        // 气泡随对应的猫爪换边，但留在翻转图层外，文字始终正向。
        LeftKeyBubbleSide.X = mirror ? 0 : bubbleSpacing;
        RightKeyBubbleSide.X = mirror ? 0 : -bubbleSpacing;
    }

    private nint OnWindowMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == GlobalHotkey.Message)
        {
            // 已注册的组合可能只投递 WM_HOTKEY，设置窗口录制时将它交给目标行。
            if (_pauseHotkey is { } pause && wParam == pause.Id)
            {
                handled = true;
                if (_hotkeyDialog?.TryRecordRegisteredHotkey(PauseHotkey.Gesture) != true)
                    ToggleInputSyncPause();
            }
            else if (_privacyHotkey is { } privacy && wParam == privacy.Id)
            {
                handled = true;
                if (_hotkeyDialog?.TryRecordRegisteredHotkey(PrivacyHotkey.Gesture) != true)
                    TogglePrivacyMode();
            }
            return 0;
        }

        bool displayChanged = message == WmDisplayChange || (message == WmDeviceChange && wParam == DeviceNodesChanged);
        if (displayChanged && _pendingDisplayRefresh is null)
        {
            // 系统可能连续发送设备和显示消息，在当前消息处理完成后统一读取一次布局。
            _pendingDisplayRefresh = Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                _pendingDisplayRefresh = null;
                RefreshDisplayLayout(window);
            });
        }

        return 0;
    }

    private void RefreshDisplayLayout(nint window, bool beforeShow = false)
    {
        try
        {
            DisplayLayout layout = _readDisplayLayout();
            if (_displayLayout?.HasSameGeometry(layout) == true)
                return;

            FinishPetDrag(savePosition: false);
            ResetPetHover();
            System.Drawing.Rectangle bounds = DesktopWindowPlacement.ReadBounds(window);
            _settings.Positions.TryGetValue(layout.Key, out DisplayPosition? position);
            bool migrating = false;
            if (position is null && _settings.Left is int left && _settings.Top is int top)
            {
                position = layout.Locate(new System.Drawing.Rectangle(left, top, bounds.Width, bounds.Height));
                migrating = position is not null;
            }

            // 切屏时系统可能已经挪过桌宠，只恢复目标组合，不能把当前位置写给旧组合。
            if (position is not null || !beforeShow)
            {
                System.Drawing.Point target = layout.Resolve(position, bounds.Size);
                if (target != bounds.Location)
                    DesktopWindowPlacement.MoveTo(window, target);
            }

            _displayLayout = layout;
            ObservePetHoverAtCursor();
            if (migrating && position is not null)
            {
                _settings.Positions[layout.Key] = position;
                _settings = _settings with { Left = null, Top = null };
                SaveSettings(showError: false);
            }
        }
        catch (Win32Exception exception)
        {
            Trace.TraceWarning("切换显示器位置失败。{0}", exception.Message);
        }
    }

    private void SavePosition(nint window)
    {
        if (_displayLayout is not DisplayLayout layout)
            return;

        try
        {
            // 拖动期间布局也可能变化。再次核对当前屏幕，避免把位置写给错误的组合。
            if (!layout.HasSameGeometry(_readDisplayLayout()))
                return;

            DisplayPosition? position = layout.Locate(DesktopWindowPlacement.ReadBounds(window));
            if (position is null)
                return;

            _settings.Positions[layout.Key] = position;
            SaveSettings();
        }
        catch (Win32Exception exception)
        {
            ReportSaveError(exception);
        }
    }

    private void RestoreClickThrough(nint window)
    {
        if (!_settings.ClickThrough)
            return;

        try
        {
            WindowInputStyle.SetClickThrough(window, true);
            IsClickThroughEnabled = true;
        }
        catch (Win32Exception exception)
        {
            Trace.TraceWarning("恢复鼠标穿透失败。{0}", exception.Message);
        }
    }

    private void SaveSettings(bool showError = true)
    {
        try
        {
            _settingsStore.Save(_settings);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (showError)
                ReportSaveError(exception);
            else
                Trace.TraceWarning("无法保存桌宠设置。{0}", exception.Message);
        }
    }

    private static void ReportSaveError(Exception exception) =>
        MessageBox.Show($"无法保存桌宠设置。\n{exception.Message}",
            "键盘助手", MessageBoxButton.OK, MessageBoxImage.Error);

    private void OnKeyPressed(KeyStroke? key)
    {
        if (IsInputSyncPaused)
            return;

        if (IsPrivacyModeEnabled || key is not KeyStroke stroke)
        {
            TapPaw(LeftPaw, 4);
            TapPaw(RightPaw, 4);
            return;
        }

        TapPaw(stroke.IsRightPaw ? RightPaw : LeftPaw, 10);
        ShowKeyBubble(stroke.IsRightPaw ? RightKeyBubble : LeftKeyBubble, stroke.Label);
    }

    private static void TapPaw(TranslateTransform paw, double depth)
    {
        var animation = new DoubleAnimation(depth, 0, TimeSpan.FromMilliseconds(135))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
        paw.BeginAnimation(TranslateTransform.YProperty, animation);
    }

    private static void ClearKeyBubble(Border bubble, Visibility visibility)
    {
        var text = (TextBlock)bubble.Child;
        text.BeginAnimation(TextBlock.TextProperty, null);
        bubble.BeginAnimation(OpacityProperty, null);
        ((TranslateTransform)bubble.RenderTransform).BeginAnimation(TranslateTransform.YProperty, null);
        bubble.Visibility = visibility;
    }

    private static void ShowKeyBubble(Border bubble, string label)
    {
        var text = (TextBlock)bubble.Child;
        var position = (TranslateTransform)bubble.RenderTransform;

        // 同一侧只显示最近按下的键，连按时直接替换并重新计时。
        var caption = new StringAnimationUsingKeyFrames { Duration = BubbleDuration, FillBehavior = FillBehavior.Stop };
        caption.KeyFrames.Add(new DiscreteStringKeyFrame(label, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        text.BeginAnimation(TextBlock.TextProperty, caption);

        var fade = new DoubleAnimationUsingKeyFrames { Duration = BubbleDuration, FillBehavior = FillBehavior.Stop };
        fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(BubbleHold)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(BubbleDuration)));
        bubble.BeginAnimation(OpacityProperty, fade);

        position.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(0, -12, BubbleDuration) { FillBehavior = FillBehavior.Stop });
    }

    private void OnMouseActivity(MouseButtonFlags buttons, short wheelDelta)
    {
        if (IsInputSyncPaused)
            return;

        UpdateMouseButton(MouseLeftLight, buttons, MouseButtonFlags.LeftDown, MouseButtonFlags.LeftUp);
        UpdateMouseButton(MouseRightLight, buttons, MouseButtonFlags.RightDown, MouseButtonFlags.RightUp);

        if ((buttons & MouseButtonFlags.Wheel) != 0 && wheelDelta != 0)
            RollMouseWheel(wheelDelta);

        FollowCursor();
    }

    private void ResetMouseFeedback()
    {
        StopMouseAnimation();
        _mouseTarget = new Vector(PetMouse.X, PetMouse.Y);
        _previousCursor = null;

        // 暂停期间可能忽略松开消息，先熄灭仍亮着的按键。
        MouseLeftLight.BeginAnimation(OpacityProperty, null);
        MouseLeftLight.Opacity = 0;
        MouseRightLight.BeginAnimation(OpacityProperty, null);
        MouseRightLight.Opacity = 0;
        MouseWheelMotion.BeginAnimation(TranslateTransform.YProperty, null);
        MouseWheelColor.BeginAnimation(SolidColorBrush.ColorProperty, null);
    }

    private static void UpdateMouseButton(UIElement light, MouseButtonFlags buttons,
        MouseButtonFlags down, MouseButtonFlags up)
    {
        if ((buttons & up) != 0)
        {
            // 快速点击的按下和松开可能在同一次绘制前到达，淡出仍会留下可见反馈。
            light.Opacity = 0;
            light.BeginAnimation(OpacityProperty,
                new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(155)) { FillBehavior = FillBehavior.Stop });
        }
        else if ((buttons & down) != 0)
        {
            light.BeginAnimation(OpacityProperty, null);
            light.Opacity = 1;
        }
    }

    private void RollMouseWheel(short wheelDelta)
    {
        TimeSpan duration = TimeSpan.FromMilliseconds(180);
        double offset = wheelDelta > 0 ? -4 : 4;
        MouseWheelMotion.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(offset, 0, duration) { FillBehavior = FillBehavior.Stop });
        MouseWheelColor.BeginAnimation(SolidColorBrush.ColorProperty,
            new ColorAnimation(Color.FromRgb(0xF1, 0x7E, 0x72), MouseWheelColor.Color, duration)
            {
                FillBehavior = FillBehavior.Stop
            });
    }

    private void FollowCursor()
    {
        if (!RawInputSource.TryGetCursorPosition(out Point current))
            return;

        Point? previous = _previousCursor;
        _previousCursor = current;
        if (previous == current)
            return;

        ObservePetHover(current);
        if (previous is not Point last)
            return;

        // 屏幕坐标以像素计，转换为窗口坐标后再用于 WPF 动画。
        MoveMouseBy(PointFromScreen(current) - PointFromScreen(last));
    }

    private void MoveMouseBy(Vector delta)
    {
        var target = new Vector(
            Math.Clamp(_mouseTarget.X + delta.X * MouseSensitivity, -MouseTravelX, MouseTravelX),
            Math.Clamp(_mouseTarget.Y + delta.Y * MouseSensitivity, -MouseTravelY, MouseTravelY));

        if (target == _mouseTarget)
            return;

        _mouseTarget = target;
        if (_isRendering)
            return;

        _isRendering = true;
        CompositionTarget.Rendering += RenderMouse;
    }

    private void RenderMouse(object? sender, EventArgs e)
    {
        TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
        if (now == _lastFrame)
            return;

        double elapsed = _lastFrame is TimeSpan previous ? (now - previous).TotalSeconds : 1.0 / 60;
        _lastFrame = now;
        // 按时间插值，让不同刷新率下的跟随速度接近。
        double step = 1 - Math.Exp(-18 * elapsed);
        PetMouse.X += (_mouseTarget.X - PetMouse.X) * step;
        PetMouse.Y += (_mouseTarget.Y - PetMouse.Y) * step;

        if (Math.Abs(_mouseTarget.X - PetMouse.X) > 0.15 || Math.Abs(_mouseTarget.Y - PetMouse.Y) > 0.15)
            return;

        PetMouse.X = _mouseTarget.X;
        PetMouse.Y = _mouseTarget.Y;
        StopMouseAnimation();
    }

    private void StopMouseAnimation()
    {
        if (!_isRendering)
            return;

        CompositionTarget.Rendering -= RenderMouse;
        _lastFrame = null;
        _isRendering = false;
    }
}

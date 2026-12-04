using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace KeyboardPet;

public partial class HotkeyDialog : Window
{
    internal HotkeyDialog(HotkeyBinding pause, HotkeyBinding privacy, Func<HotkeyGesture, string?> checkHotkeyAvailability,
        Func<HotkeyBinding, HotkeyBinding, string?> applyHotkeys)
    {
        InitializeComponent();
        _checkHotkeyAvailability = checkHotkeyAvailability;
        _applyHotkeys = applyHotkeys;

        var keys = SupportedKeys
            .Select(key => new { Key = key, Label = HotkeyGesture.GetKeyLabel(key) })
            .ToArray();
        PauseTriggerInput.ItemsSource = keys;
        PrivacyTriggerInput.ItemsSource = keys;
        LoadHotkeys(pause, privacy);
    }

    private const int SuggestionCount = 3;

    private static readonly Key[] SupportedKeys = Enum.GetValues<Key>().Where(HotkeyGesture.IsSupportedKey).Distinct().ToArray();

    private static readonly HotkeyModifiers[] AlternativeModifiers =
    [
        HotkeyModifiers.Control | HotkeyModifiers.Alt,
        HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift,
        HotkeyModifiers.Control | HotkeyModifiers.Shift,
        HotkeyModifiers.Alt | HotkeyModifiers.Shift,
        HotkeyModifiers.Control,
        HotkeyModifiers.Alt
    ];

    private readonly Func<HotkeyGesture, string?> _checkHotkeyAvailability;
    private readonly Func<HotkeyBinding, HotkeyBinding, string?> _applyHotkeys;
    private Button? _recordingButton;
    private HotkeyRow? _editedRow;
    private bool _loadingInputs = true;

    internal bool IsRecording => _recordingButton is not null;

    internal bool TryRecordUnavailableHotkey(ushort virtualKey)
    {
        if (!IsRecording)
            return false;

        // 已被系统或其他程序接收的组合可能没有 WPF 按键事件，用原始键盘包补录。
        Key key = KeyInterop.KeyFromVirtualKey(virtualKey);
        if (CreateGesture(key, Keyboard.Modifiers) is not { } hotkey || _checkHotkeyAvailability(hotkey) is null)
            return false;

        ApplyRecording(hotkey);
        return true;
    }

    internal bool TryRecordRegisteredHotkey(HotkeyGesture hotkey)
    {
        if (_recordingButton is null)
            return false;

        ApplyRecording(hotkey);
        return true;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (_recordingButton is null)
            return;

        // 录制中的按键不再传给按钮、下拉菜单或窗口的默认操作。
        e.Handled = true;
        if (e.IsRepeat)
            return;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        RecordKey(key, e.KeyboardDevice.Modifiers);
    }

    protected override void OnDeactivated(EventArgs e)
    {
        StopRecording();
        base.OnDeactivated(e);
    }

    private void StartRecording(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.Focus();
        _recordingButton = button;
        HotkeyError.Visibility = Visibility.Collapsed;
        string target = button == PauseRecordButton ? "暂停键鼠同步" : "隐私模式";
        ShowRecordingStatus($"正在录制「{target}」。请按下组合键，按 Esc 取消。");
    }

    private void StopRecordingOnFocusLost(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender == _recordingButton)
            StopRecording();
    }

    private void RecordKey(Key key, ModifierKeys modifiers)
    {
        if (key == Key.Escape)
        {
            StopRecording();
            return;
        }

        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return;

        if (CreateGesture(key, modifiers) is not { } hotkey)
        {
            ShowRecordingStatus("请按 Ctrl 或 Alt，可加 Shift，再按字母、数字或 F1–F11。按 Esc 取消。");
            return;
        }

        ApplyRecording(hotkey);
    }

    private static HotkeyGesture? CreateGesture(Key key, ModifierKeys modifiers)
    {
        HotkeyModifiers combination = 0;
        if ((modifiers & ModifierKeys.Control) != 0)
            combination |= HotkeyModifiers.Control;
        if ((modifiers & ModifierKeys.Alt) != 0)
            combination |= HotkeyModifiers.Alt;
        if ((modifiers & ModifierKeys.Shift) != 0)
            combination |= HotkeyModifiers.Shift;

        var hotkey = new HotkeyGesture(combination, key);
        return hotkey.IsValid() && (modifiers & ModifierKeys.Windows) == 0 ? hotkey : null;
    }

    private void ApplyRecording(HotkeyGesture hotkey) =>
        SetDraftGesture(_recordingButton == PauseRecordButton ? HotkeyRow.Pause : HotkeyRow.Privacy, hotkey);

    private void UseSuggestedHotkey(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not Button { DataContext: HotkeyGesture hotkey })
            return;

        HotkeyRow row = sender == PauseSuggestions ? HotkeyRow.Pause : HotkeyRow.Privacy;
        SetDraftGesture(row, hotkey);
        (row == HotkeyRow.Pause ? PauseRecordButton : PrivacyRecordButton).Focus();
    }

    private void SetDraftGesture(HotkeyRow row, HotkeyGesture hotkey)
    {
        // 填完一组组合再刷新预检，避免把中间状态当成候选组合。
        _loadingInputs = true;
        if (row == HotkeyRow.Pause)
            LoadHotkey(hotkey, PauseControlInput, PauseAltInput, PauseShiftInput, PauseTriggerInput);
        else
            LoadHotkey(hotkey, PrivacyControlInput, PrivacyAltInput, PrivacyShiftInput, PrivacyTriggerInput);

        _loadingInputs = false;
        _editedRow = row;
        StopRecording();
        HotkeyError.Visibility = Visibility.Collapsed;
        RefreshHotkeyPreviews();
    }

    private void ShowRecordingStatus(string message)
    {
        RecordingStatus.Text = message;
        RecordingStatus.Visibility = Visibility.Visible;
    }

    private void StopRecording()
    {
        _recordingButton = null;
        RecordingStatus.Visibility = Visibility.Collapsed;
    }

    private void LoadHotkeys(HotkeyBinding pause, HotkeyBinding privacy)
    {
        _loadingInputs = true;
        PauseEnabledInput.IsChecked = pause.Enabled;
        PrivacyEnabledInput.IsChecked = privacy.Enabled;
        LoadHotkey(pause.Gesture, PauseControlInput, PauseAltInput, PauseShiftInput, PauseTriggerInput);
        LoadHotkey(privacy.Gesture, PrivacyControlInput, PrivacyAltInput, PrivacyShiftInput, PrivacyTriggerInput);
        _loadingInputs = false;
        _editedRow = null;
        RefreshHotkeyPreviews();
    }

    private void HotkeyInputChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingInputs)
            return;

        // 切换启用状态只改变冲突是否成立，提示仍跟随最近录制或编辑的那一行。
        if (e.OriginalSource != PauseEnabledInput && e.OriginalSource != PrivacyEnabledInput)
            _editedRow = sender == PauseRow ? HotkeyRow.Pause : HotkeyRow.Privacy;

        HotkeyError.Visibility = Visibility.Collapsed;
        RefreshHotkeyPreviews();
    }

    private void RefreshHotkeyPreviews()
    {
        HotkeyBinding pause = ReadPauseHotkey();
        HotkeyBinding privacy = ReadPrivacyHotkey();
        bool pauseValid = pause.Gesture.IsValid();
        bool privacyValid = privacy.Gesture.IsValid();
        PauseGesturePreview.Text = pauseValid ? pause.Gesture.ToString() : "组合未完成";
        PrivacyGesturePreview.Text = privacyValid ? privacy.Gesture.ToString() : "组合未完成";

        ShowConflict(PauseConflict, PauseSuggestions, GetConflictMessage(pause, privacy, pauseValid, HotkeyRow.Pause, "隐私模式"),
            pause.Gesture, privacy);
        ShowConflict(PrivacyConflict, PrivacySuggestions, GetConflictMessage(privacy, pause, privacyValid, HotkeyRow.Privacy, "暂停键鼠同步"),
            privacy.Gesture, pause);
    }

    private string? GetConflictMessage(HotkeyBinding current, HotkeyBinding other, bool valid,
        HotkeyRow row, string otherName)
    {
        if (!valid)
            return null;

        bool edited = _editedRow == row;
        if (other.Enabled && current.Gesture == other.Gesture)
        {
            if (!edited && !(_editedRow is null && current.Enabled))
                return null;

            string duplicate = current.Enabled
                ? $"与已启用的「{otherName}」快捷键重复，请更换组合。"
                : $"与已启用的「{otherName}」快捷键重复，启用前请更换组合。";
            string? availability = _checkHotkeyAvailability(current.Gesture);
            return availability is null ? duplicate : $"{duplicate}\n{availability}";
        }

        return current.Enabled || edited ? _checkHotkeyAvailability(current.Gesture) : null;
    }

    private void ShowConflict(TextBlock warning, ItemsControl suggestions, string? message,
        HotkeyGesture conflict, HotkeyBinding other)
    {
        warning.Text = message ?? string.Empty;
        warning.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        suggestions.ItemsSource = message is null ? null : GetSuggestions(conflict, other);
    }

    private List<HotkeyGesture> GetSuggestions(HotkeyGesture conflict, HotkeyBinding other)
    {
        // 优先保留录下的修饰键，然后按主键从近到远检查。
        var keys = SupportedKeys.OrderBy(key => Math.Abs((int)key - (int)conflict.TriggerKey)).ToArray();
        var suggestions = new List<HotkeyGesture>(SuggestionCount);
        foreach (HotkeyModifiers modifiers in AlternativeModifiers.Prepend(conflict.Modifiers).Distinct())
        {
            foreach (Key key in keys)
            {
                var candidate = new HotkeyGesture(modifiers, key);
                if (candidate == conflict || (other.Enabled && candidate == other.Gesture)
                    || _checkHotkeyAvailability(candidate) is not null)
                    continue;

                suggestions.Add(candidate);
                if (suggestions.Count == SuggestionCount)
                    return suggestions;
            }
        }

        return suggestions;
    }

    private static void LoadHotkey(HotkeyGesture hotkey, CheckBox control, CheckBox alt, CheckBox shift, ComboBox trigger)
    {
        control.IsChecked = (hotkey.Modifiers & HotkeyModifiers.Control) != 0;
        alt.IsChecked = (hotkey.Modifiers & HotkeyModifiers.Alt) != 0;
        shift.IsChecked = (hotkey.Modifiers & HotkeyModifiers.Shift) != 0;
        trigger.SelectedValue = hotkey.TriggerKey;
    }

    private static HotkeyGesture ReadHotkey(CheckBox control, CheckBox alt, CheckBox shift, ComboBox trigger)
    {
        HotkeyModifiers modifiers = 0;
        if (control.IsChecked == true)
            modifiers |= HotkeyModifiers.Control;
        if (alt.IsChecked == true)
            modifiers |= HotkeyModifiers.Alt;
        if (shift.IsChecked == true)
            modifiers |= HotkeyModifiers.Shift;

        return new HotkeyGesture(modifiers, trigger.SelectedValue is Key key ? key : Key.None);
    }

    private HotkeyBinding ReadPauseHotkey() =>
        new HotkeyBinding(ReadHotkey(PauseControlInput, PauseAltInput, PauseShiftInput, PauseTriggerInput),
            PauseEnabledInput.IsChecked == true);

    private HotkeyBinding ReadPrivacyHotkey() =>
        new HotkeyBinding(ReadHotkey(PrivacyControlInput, PrivacyAltInput, PrivacyShiftInput, PrivacyTriggerInput),
            PrivacyEnabledInput.IsChecked == true);

    private void ConfirmHotkey(object sender, RoutedEventArgs e)
    {
        StopRecording();
        string? error = _applyHotkeys(ReadPauseHotkey(), ReadPrivacyHotkey());
        if (error is not null)
        {
            RefreshHotkeyPreviews();
            HotkeyError.Text = error;
            HotkeyError.Visibility = Visibility.Visible;
            return;
        }

        DialogResult = true;
    }

    private void RestoreDefaults(object sender, RoutedEventArgs e)
    {
        StopRecording();
        // 恢复默认先回填表单，仍由确定按钮统一检查冲突并保存。
        LoadHotkeys(new HotkeyBinding(DesktopSettings.DefaultPauseSyncHotkey, Enabled: true),
            new HotkeyBinding(DesktopSettings.DefaultPrivacyHotkey, Enabled: true));
        HotkeyError.Text = string.Empty;
        HotkeyError.Visibility = Visibility.Collapsed;
    }

    private enum HotkeyRow
    {
        Pause,
        Privacy
    }
}

using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;

namespace KeyboardPet;

public partial class MainWindow
{
    private readonly DispatcherTimer _sleepTimer;
    private PetRestState _petRestState;
    private long _lastPetInput;

    internal bool IsAutoSleepEnabled => _settings.AutoSleep;

    internal int SleepMinutes => _settings.SleepMinutes;

    internal void ToggleAutoSleep()
    {
        _settings = _settings with { AutoSleep = !IsAutoSleepEnabled };
        RestartAutoSleep();
        _trayMenu?.RefreshSleepOptions();
        SaveSettings();
    }

    internal void SetSleepInterval(int minutes)
    {
        if (!DesktopSettings.IsValidInterval(minutes) || minutes == SleepMinutes)
            return;

        _settings = _settings with { SleepMinutes = minutes };
        RestartAutoSleep();
        _trayMenu?.RefreshSleepOptions();
        SaveSettings();
    }

    internal void EditSleepInterval() => EditCatInterval("睡觉等待时间", SleepMinutes, SetSleepInterval);

    private void RestartAutoSleep()
    {
        _sleepTimer.Stop();
        ClearPetRestPose();
        _lastPetInput = Stopwatch.GetTimestamp();
        if (IsAutoSleepEnabled && !IsInputSyncPaused)
            _sleepTimer.Start();
    }

    private void CheckPetIdle(object? sender, EventArgs e)
    {
        if (!IsAutoSleepEnabled || IsInputSyncPaused || _petRestState != PetRestState.Awake
            || _petDrag is not null || !RestingCat.IsVisible
            || Stopwatch.GetElapsedTime(_lastPetInput) < TimeSpan.FromMinutes(SleepMinutes))
            return;

        _sleepTimer.Stop();
        ResetPetHover();
        ResetKeyboardFeedback();
        ResetMouseFeedback();
        _petRestState = PetRestState.Sleeping;
        RestingCat.SetSleepPose();
    }

    private bool AllowAwakePetFeedback()
    {
        if (!IsAutoSleepEnabled)
            return true;

        _lastPetInput = Stopwatch.GetTimestamp();
        if (_petRestState == PetRestState.Awake)
            return true;

        // 唤醒输入仍由 Windows 正常交给前台窗口，桌宠只在伸完懒腰后显示后续输入。
        if (_petRestState == PetRestState.Sleeping)
        {
            _petRestState = PetRestState.Stretching;
            RestingCat.PlayWakeStretch(LeftPaw, RightPaw, FinishPetWake);
        }

        return false;
    }

    private void FinishPetWake()
    {
        if (_petRestState != PetRestState.Stretching)
            return;

        RestartAutoSleep();
    }

    private void ClearPetRestPose()
    {
        if (_petRestState == PetRestState.Awake)
            return;

        _petRestState = PetRestState.Awake;
        RestingCat.ClearSleepPose();
        ResetKeyboardFeedback();
        if (!IsInputSyncPaused && RawInputSource.TryGetCursorPosition(out Point cursor))
            _previousCursor = cursor;
    }

    private enum PetRestState
    {
        Awake,
        Sleeping,
        Stretching
    }
}

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace KeyboardPet;

[Flags]
internal enum MouseButtonFlags : ushort
{
    LeftDown = 0x0001,
    LeftUp = 0x0002,
    RightDown = 0x0004,
    RightUp = 0x0008,
    Wheel = 0x0400
}

internal sealed class RawInputSource : IDisposable
{
    public RawInputSource(HwndSource source, Func<bool> isPaused, Func<bool> hideKeyDetails,
        Func<bool> isRecordingHotkey, Func<ushort, bool> tryRecordHotkey, Action<KeyStroke?> keyPressed,
        Action<nint, ushort, bool> keyStateChanged, Action<nint> keyboardRemoved,
        Action<MouseButtonFlags, short> mouseActivity, Func<bool> allowPetFeedback)
    {
        _source = source;
        _isPaused = isPaused;
        _hideKeyDetails = hideKeyDetails;
        _isRecordingHotkey = isRecordingHotkey;
        _tryRecordHotkey = tryRecordHotkey;
        _keyPressed = keyPressed;
        _keyStateChanged = keyStateChanged;
        _keyboardRemoved = keyboardRemoved;
        _mouseActivity = mouseActivity;
        _allowPetFeedback = allowPetFeedback;

        source.AddHook(WindowProc);
        try
        {
            RegisterDevices(source.Handle, InputSink);
        }
        catch
        {
            source.RemoveHook(WindowProc);
            throw;
        }
    }

    private const int WmInput = 0x00FF;
    private const int WmInputDeviceChange = 0x00FE;
    private const int DeviceRemoval = 2;
    private const uint RidInput = 0x10000003;
    private const uint InputSink = 0x00000100;
    private const uint DeviceNotify = 0x00002000;
    private const uint Remove = 0x00000001;
    private const uint MouseType = 0;
    private const uint KeyboardType = 1;
    private const ushort KeyBreak = 0x0001;
    private const ushort InvalidKeyCode = 0x00FF;
    private const ushort MouseMoveAbsolute = 0x0001;

    private static readonly uint PacketSize = (uint)Marshal.SizeOf<RawInputPacket>();
    private static readonly uint HeaderSize = (uint)Marshal.SizeOf<RawInputHeader>();
    private static readonly uint KeyboardSize = (uint)Marshal.SizeOf<RawKeyboard>();
    private static readonly uint MouseSize = (uint)Marshal.SizeOf<RawMouse>();

    private readonly HwndSource _source;
    private readonly Func<bool> _isPaused;
    private readonly Func<bool> _hideKeyDetails;
    private readonly Func<bool> _isRecordingHotkey;
    private readonly Func<ushort, bool> _tryRecordHotkey;
    private readonly Action<KeyStroke?> _keyPressed;
    private readonly Action<nint, ushort, bool> _keyStateChanged;
    private readonly Action<nint> _keyboardRemoved;
    private readonly Action<MouseButtonFlags, short> _mouseActivity;
    private readonly Func<bool> _allowPetFeedback;
    private bool _disposed;

    public static bool TryGetCursorPosition(out Point point)
    {
        bool succeeded = GetCursorPos(out NativePoint position);
        point = succeeded ? new Point(position.X, position.Y) : default;
        return succeeded;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (!_source.IsDisposed)
            _source.RemoveHook(WindowProc);

        try
        {
            RegisterDevices(0, Remove);
        }
        catch (Win32Exception exception)
        {
            Trace.TraceWarning("注销 Raw Input 失败。{0}", exception.Message);
        }
    }

    private nint WindowProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == WmInputDeviceChange && wParam == DeviceRemoval)
            _keyboardRemoved(lParam);

        if (message != WmInput)
            return 0;

        // 暂停同步时只为显式开启的录制读取键盘，仍由默认窗口过程清理消息。
        bool isPaused = _isPaused();
        if (isPaused && !_isRecordingHotkey())
            return 0;

        uint size = PacketSize;
        uint read = GetRawInputData(lParam, RidInput, out RawInputPacket packet, ref size, HeaderSize);
        if (read == uint.MaxValue || read < HeaderSize)
            return 0;

        if (packet.Header.Type == KeyboardType && read >= HeaderSize + KeyboardSize)
        {
            ReportKeyboard(packet.Body.Keyboard, packet.Header.Device);
        }
        else if (!isPaused && packet.Header.Type == MouseType && read >= HeaderSize + MouseSize)
        {
            ReportMouse(packet.Body.Mouse);
        }

        // 交回默认窗口过程，Windows 仍需完成前台 Raw Input 消息的清理。
        return 0;
    }

    private void ReportKeyboard(RawKeyboard key, nint device)
    {
        if (key.MakeCode == InvalidKeyCode || key.VirtualKey >= InvalidKeyCode)
            return;

        bool pressed = (key.Flags & KeyBreak) == 0;
        bool recorded = pressed && _tryRecordHotkey(key.VirtualKey);
        if (_isPaused() || !_allowPetFeedback() || recorded)
            return;

        // 隐私模式只发送匿名敲击，按下和松开的物理键位都不交给键盘画面。
        if (_hideKeyDetails())
        {
            if (pressed)
                _keyPressed(null);
            return;
        }

        if (pressed)
        {
            KeyStroke stroke = KeyStroke.FromRaw(key.MakeCode, key.Flags, key.VirtualKey);
            _keyStateChanged(device, stroke.PhysicalScanCode, true);
            _keyPressed(stroke);
        }
        else
        {
            _keyStateChanged(device, KeyStroke.GetPhysicalScanCode(key.MakeCode, key.Flags, key.VirtualKey), false);
        }
    }

    private void ReportMouse(RawMouse mouse)
    {
        // 部分设备会发出没有任何位移或按键变化的报告，忽略这类报告才能正确判断闲置。
        if (mouse.ButtonFlags == 0 && (mouse.Flags & MouseMoveAbsolute) == 0
            && mouse.LastX == 0 && mouse.LastY == 0)
            return;

        if (_allowPetFeedback())
            _mouseActivity(mouse.ButtonFlags, mouse.ButtonData);
    }

    private static void RegisterDevices(nint window, uint flags)
    {
        const ushort genericDesktopPage = 0x01;
        const ushort mouseUsage = 0x02;
        const ushort keyboardUsage = 0x06;

        RawInputDevice[] devices =
        [
            new() { UsagePage = genericDesktopPage, Usage = mouseUsage, Flags = flags, Window = window },
            new() { UsagePage = genericDesktopPage, Usage = keyboardUsage,
                Flags = flags == InputSink ? InputSink | DeviceNotify : flags, Window = window }
        ];

        if (!RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RawInputDevice>()))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public nint Window;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputHeader
    {
        public uint Type;
        public uint Size;
        public nint Device;
        public nuint WParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawKeyboard
    {
        public ushort MakeCode;
        public ushort Flags;
        public ushort Reserved;
        public ushort VirtualKey;
        public uint Message;
        public uint ExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputPacket
    {
        public RawInputHeader Header;
        public RawInputBody Body;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct RawInputBody
    {
        [FieldOffset(0)]
        public RawKeyboard Keyboard;

        [FieldOffset(0)]
        public RawMouse Mouse;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct RawMouse
    {
        [FieldOffset(0)]
        public ushort Flags;

        [FieldOffset(4)]
        public MouseButtonFlags ButtonFlags;

        // 同一个字段在滚轮事件中表示有符号增量，正负值区分滚动方向。
        [FieldOffset(6)]
        public short ButtonData;

        [FieldOffset(12)]
        public int LastX;

        [FieldOffset(16)]
        public int LastY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterRawInputDevices(RawInputDevice[] devices, uint count, uint size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputData(nint input, uint command, out RawInputPacket packet,
        ref uint size, uint headerSize);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out NativePoint position);
}

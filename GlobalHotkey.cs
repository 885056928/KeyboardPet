using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace KeyboardPet;

internal sealed class GlobalHotkey : IDisposable
{
    public GlobalHotkey(HwndSource source, int id, HotkeyGesture hotkey)
    {
        _source = source;
        Id = id;
        uint modifiers = (uint)hotkey.Modifiers | NoRepeat;
        uint key = (uint)KeyInterop.VirtualKeyFromKey(hotkey.TriggerKey);
        if (!RegisterHotKey(source.Handle, Id, modifiers, key))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    public const int Message = 0x0312;
    public const int AlreadyRegistered = 1409;
    private const uint NoRepeat = 0x4000;

    private readonly HwndSource _source;
    public int Id { get; }

    public void Dispose()
    {
        if (!_source.IsDisposed && !UnregisterHotKey(_source.Handle, Id))
            Trace.TraceWarning("注销全局快捷键失败。{0}", new Win32Exception(Marshal.GetLastPInvokeError()).Message);
    }

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(nint window, int id);
}

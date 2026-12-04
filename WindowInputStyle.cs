using System.ComponentModel;
using System.Runtime.InteropServices;

namespace KeyboardPet;

internal static class WindowInputStyle
{
    private const int ExtendedStyle = -20;
    private const int TransparentToMouse = 0x00000020;

    public static void SetClickThrough(nint window, bool enabled)
    {
        int current = GetWindowLongW(window, ExtendedStyle);
        int error = Marshal.GetLastPInvokeError();
        if (current == 0 && error != 0)
            throw new Win32Exception(error);

        // WPF 的透明窗已经是分层窗口。只切换 WS_EX_TRANSPARENT，让系统决定点击落点。
        int updated = enabled ? current | TransparentToMouse : current & ~TransparentToMouse;
        if (updated == current)
            return;

        int previous = SetWindowLongW(window, ExtendedStyle, updated);
        error = Marshal.GetLastPInvokeError();
        if (previous == 0 && error != 0)
            throw new Win32Exception(error);
    }

    // 窗口扩展样式是 32 位字段，读写它无需指针大小的返回值。
    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern int GetWindowLongW(nint window, int index);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern int SetWindowLongW(nint window, int index, int value);
}

using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

namespace KeyboardPet;

internal static class DesktopWindowPlacement
{
    private const uint NoSize = 0x0001;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivate = 0x0010;

    public static Rectangle ReadBounds(nint window)
    {
        if (!GetWindowRect(window, out WindowBounds bounds))
            throw new Win32Exception(Marshal.GetLastPInvokeError());

        return Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
    }

    public static void MoveTo(nint window, Point position)
    {
        if (!SetWindowPos(window, 0, position.X, position.Y, 0, 0, NoSize | NoZOrder | NoActivate))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowBounds
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out WindowBounds bounds);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y,
        int width, int height, uint flags);
}

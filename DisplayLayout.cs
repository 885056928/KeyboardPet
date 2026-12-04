using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

namespace KeyboardPet;

internal sealed record DisplayMonitor(string Id, Rectangle WorkArea, bool IsPrimary);

internal sealed record DisplayPosition(string MonitorId, int OffsetX, int OffsetY);

internal sealed class DisplayLayout
{
    public DisplayLayout(IEnumerable<DisplayMonitor> monitors)
    {
        _monitors = monitors.OrderBy(monitor => monitor.Id, StringComparer.Ordinal).ToArray();
        _primary = _monitors.FirstOrDefault(monitor => monitor.IsPrimary) ?? _monitors.First();
        Key = string.Join('|', _monitors.Select(monitor => monitor.Id));
    }

    private const uint PrimaryMonitor = 0x00000001;
    private const uint ActiveDisplay = 0x00000001;
    private const uint MonitorInterfaceName = 0x00000001;
    private const int DefaultInset = 18;

    private readonly DisplayMonitor[] _monitors;
    private readonly DisplayMonitor _primary;

    public string Key { get; }

    public static DisplayLayout Capture()
    {
        var monitors = new List<DisplayMonitor>();
        int error = 0;

        // 每次直接枚举当前桌面，避免设备变更消息先于框架的屏幕缓存刷新。
        bool AddMonitor(nint monitor, nint dc, nint bounds, nint data)
        {
            var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfoW(monitor, ref info))
            {
                error = Marshal.GetLastPInvokeError();
                return false;
            }

            NativeRectangle area = info.WorkArea;
            monitors.Add(new DisplayMonitor(ReadMonitorId(info.DeviceName),
                Rectangle.FromLTRB(area.Left, area.Top, area.Right, area.Bottom),
                (info.Flags & PrimaryMonitor) != 0));
            return true;
        }

        if (!EnumDisplayMonitors(0, 0, AddMonitor, 0) || monitors.Count == 0)
            throw new Win32Exception(error != 0 ? error : Marshal.GetLastPInvokeError(), "无法枚举当前显示器。");

        return new DisplayLayout(monitors);
    }

    public bool HasSameGeometry(DisplayLayout other) => _monitors.SequenceEqual(other._monitors);

    public DisplayPosition? Locate(Rectangle window)
    {
        long centerX = (long)window.Left + window.Width / 2;
        long centerY = (long)window.Top + window.Height / 2;
        DisplayMonitor? monitor = _monitors.FirstOrDefault(item => Contains(item.WorkArea, centerX, centerY));

        return monitor is null ? null : new DisplayPosition(monitor.Id,
            window.Left - monitor.WorkArea.Left, window.Top - monitor.WorkArea.Top);
    }

    public Point Resolve(DisplayPosition? position, Size window)
    {
        DisplayMonitor? monitor = position is null ? null : _monitors.FirstOrDefault(item => item.Id == position.MonitorId);
        if (position is not null && monitor is not null)
        {
            Rectangle area = monitor.WorkArea;
            long left = (long)area.Left + position.OffsetX;
            long top = (long)area.Top + position.OffsetY;

            // 保存副屏内的偏移，屏幕移到主屏另一侧时也能恢复到原屏幕。
            if (Contains(area, left + window.Width / 2, top + window.Height / 2))
                return new Point((int)left, (int)top);
        }

        Rectangle primaryArea = _primary.WorkArea;
        return new Point(Math.Max(primaryArea.Left, primaryArea.Right - window.Width - DefaultInset),
            Math.Max(primaryArea.Top, primaryArea.Bottom - window.Height - DefaultInset));
    }

    private static bool Contains(Rectangle area, long x, long y) =>
        x >= area.Left && x < area.Right && y >= area.Top && y < area.Bottom;

    private static string ReadMonitorId(string deviceName)
    {
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        uint size = (uint)Marshal.SizeOf<DisplayDevice>();

        // GDI 的 DISPLAY 编号可能随插拔变化，优先使用物理显示器的设备接口名。
        for (uint index = 0; ; index++)
        {
            var device = new DisplayDevice { Size = size };
            if (!EnumDisplayDevicesW(deviceName, index, ref device, MonitorInterfaceName))
                break;

            if ((device.Flags & ActiveDisplay) != 0 && !string.IsNullOrWhiteSpace(device.Id))
                ids.Add(device.Id.ToUpperInvariant());
        }

        return ids.Count == 0 ? $"GDI:{deviceName.ToUpperInvariant()}" : string.Join(';', ids);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRectangle
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public uint Size;
        public NativeRectangle Bounds;
        public NativeRectangle WorkArea;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public uint Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool MonitorCallback(nint monitor, nint dc, nint bounds, nint data);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorCallback callback, nint data);

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevicesW(string device, uint index, ref DisplayDevice info, uint flags);
}

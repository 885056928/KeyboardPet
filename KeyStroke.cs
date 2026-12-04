using System.Runtime.InteropServices;
using System.Text;

namespace KeyboardPet;

internal readonly record struct KeyStroke(bool IsRightPaw, string Label, ushort PhysicalScanCode)
{
    public const ushort PauseScanCode = 0xE11D;
    private const ushort ExtendedKey = 0x0002;
    private const ushort PausePrefix = 0x0004;
    private const uint VirtualKeyToExtendedScanCode = 4;

    public static KeyStroke FromRaw(ushort makeCode, ushort flags, ushort virtualKey)
    {
        ushort physicalScanCode = GetPhysicalScanCode(makeCode, flags, virtualKey);
        int scanCode = physicalScanCode & 0xFF;
        bool extended = (physicalScanCode >> 8) == 0xE0;
        bool pausePrefix = (physicalScanCode >> 8) == 0xE1;
        bool left = !pausePrefix && (extended ? scanCode == 0x5B : IsLeftPosition(scanCode));
        return new KeyStroke(!left, GetLabel(virtualKey, scanCode, extended, left), physicalScanCode);
    }

    public static ushort GetPhysicalScanCode(ushort makeCode, ushort flags, ushort virtualKey)
    {
        // 这些特殊键的扫描码可能随驱动或修饰键变化，统一到同一个键帽。
        if (virtualKey is 0x03 or 0x13)
            return PauseScanCode;
        if (virtualKey == 0x2C)
            return 0xE037;
        if (virtualKey == 0x90)
            return 0x0045;

        // 部分多媒体键没有 MakeCode，可从虚拟键补齐。
        if (makeCode == 0)
            return (ushort)MapVirtualKeyW(virtualKey, VirtualKeyToExtendedScanCode);

        int prefix = (flags & ExtendedKey) != 0 ? 0xE000 : (flags & PausePrefix) != 0 ? 0xE100 : 0;
        return (ushort)(prefix | (makeCode & 0x7F));
    }

    private static bool IsLeftPosition(int scanCode) => scanCode is
        >= 0x01 and <= 0x06 or         // Esc、1–5
        >= 0x0F and <= 0x14 or         // Tab、Q–T
        >= 0x1D and <= 0x22 or         // 左 Ctrl、A–G
        0x29 or 0x2A or                // 主键区左上角、左 Shift
        >= 0x2C and <= 0x30 or         // Z–B
        >= 0x38 and <= 0x40 or         // 左 Alt、空格、Caps Lock、F1–F6
        0x56;                         // ISO 布局里左 Shift 旁的附加键

    private static string GetLabel(ushort virtualKey, int scanCode, bool extended, bool left)
    {
        string? label = virtualKey switch
        {
            >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)virtualKey).ToString(),
            >= 0x60 and <= 0x69 => $"Num {virtualKey - 0x60}",
            >= 0x70 and <= 0x87 => $"F{virtualKey - 0x6F}",
            0x08 => "Backspace",
            0x09 => "Tab",
            0x0D => extended ? "Num Enter" : "Enter",
            0x10 or 0xA0 or 0xA1 => left ? "左 Shift" : "右 Shift",
            0x11 or 0xA2 or 0xA3 => left ? "左 Ctrl" : "右 Ctrl",
            0x12 or 0xA4 or 0xA5 => left ? "左 Alt" : "右 Alt",
            0x13 => "Pause",
            0x14 => "Caps Lock",
            0x1B => "Esc",
            0x20 => "Space",
            0x21 => "Page Up",
            0x22 => "Page Down",
            0x23 => "End",
            0x24 => "Home",
            0x25 => "←",
            0x26 => "↑",
            0x27 => "→",
            0x28 => "↓",
            0x2C => "PrtSc",
            0x2D => "Insert",
            0x2E => "Delete",
            0x5B => "左 Win",
            0x5C => "右 Win",
            _ => null
        };

        if (label is not null)
            return label;

        var buffer = new StringBuilder(48);
        int keyNameFlags = (scanCode << 16) | (extended ? 1 << 24 : 0);
        return GetKeyNameTextW(keyNameFlags, buffer, buffer.Capacity) > 0 ? buffer.ToString() : "按键";
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint MapVirtualKeyW(uint code, uint mapType);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetKeyNameTextW(int keyNameFlags, StringBuilder buffer, int capacity);
}

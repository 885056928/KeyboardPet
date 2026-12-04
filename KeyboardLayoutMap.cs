namespace KeyboardPet;

internal enum KeyboardLayoutKind
{
    Tenkeyless87 = 87,
    Compact98 = 98,
    Full104 = 104,
    Full108 = 108
}

internal readonly record struct KeyboardKeyCap(string Label, ushort ScanCode, double X, double Y, double Width, double Height, bool Accent);

internal static class KeyboardLayoutMap
{
    public const KeyboardLayoutKind Default = KeyboardLayoutKind.Compact98;
    public const double FullWidth = 23.2;
    public const double Height = 6.3;

    private static readonly KeyboardKeyCap[] Tenkeyless = CreateKeys(compact: false, numberPad: false, mediaKeys: false);
    private static readonly KeyboardKeyCap[] Compact = CreateKeys(compact: true, numberPad: true, mediaKeys: false);
    private static readonly KeyboardKeyCap[] Full = CreateKeys(compact: false, numberPad: true, mediaKeys: false);
    private static readonly KeyboardKeyCap[] FullWithMedia = CreateKeys(compact: false, numberPad: true, mediaKeys: true);

    public static IReadOnlyList<KeyboardKeyCap> GetKeys(KeyboardLayoutKind layout) => layout switch
    {
        KeyboardLayoutKind.Tenkeyless87 => Tenkeyless,
        KeyboardLayoutKind.Full104 => Full,
        KeyboardLayoutKind.Full108 => FullWithMedia,
        _ => Compact
    };

    private static KeyboardKeyCap[] CreateKeys(bool compact, bool numberPad, bool mediaKeys)
    {
        var keys = new List<KeyboardKeyCap>();
        Add("Esc", 0x01, 0, 0, accent: true);
        for (int index = 0; index < 12; index++)
        {
            double position = compact ? 1.35 + index : 2 + index + index / 4 * 0.5;
            ushort scanCode = (ushort)(index < 10 ? 0x3B + index : 0x57 + index - 10);
            Add($"F{index + 1}", scanCode, position, 0);
        }

        // 用标准键宽描述 ANSI 主键区，紧凑布局压缩右 Shift 并将方向键嵌入底部。
        Add("~", 0x29, 0, 1.3);
        Row(1, 1.3, 0x02, "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=");
        Add("⌫", 0x0E, 13, 1.3, 2, accent: true);
        Add("Tab", 0x0F, 0, 2.3, 1.5, accent: true);
        Row(1.5, 2.3, 0x10, "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P", "[", "]");
        Add("\\", 0x2B, 13.5, 2.3, 1.5);
        Add("Caps", 0x3A, 0, 3.3, 1.75, accent: true);
        Row(1.75, 3.3, 0x1E, "A", "S", "D", "F", "G", "H", "J", "K", "L", ";", "'");
        Add("Enter", 0x1C, 12.75, 3.3, 2.25, accent: true);
        Add("Shift", 0x2A, 0, 4.3, 2.25, accent: true);
        Row(2.25, 4.3, 0x2C, "Z", "X", "C", "V", "B", "N", "M", ",", ".", "/");
        Add("Shift", 0x36, 12.25, 4.3, compact ? 1.75 : 2.75, accent: true);
        Add("Ctrl", 0x1D, 0, 5.3, 1.25, accent: true);
        Add("Win", 0xE05B, 1.25, 5.3, 1.25, accent: true);
        Add("Alt", 0x38, 2.5, 5.3, 1.25, accent: true);
        Add("Space", 0x39, 3.75, 5.3, 6.25, accent: true);
        Add("Alt", 0xE038, 10, 5.3, 1.25, accent: true);

        if (compact)
        {
            // 通用 Fn 由键盘固件处理，没有可绑定的 Windows 扫描码。
            Add("Fn", 0, 11.25, 5.3, accent: true);
            Add("Ctrl", 0xE01D, 12.25, 5.3, accent: true);
            AddArrows(13.25);
            Add("Del", 0xE053, 16.6, 0);
            Add("Home", 0xE047, 17.6, 0);
            Add("PgUp", 0xE049, 18.6, 0);
            Add("PgDn", 0xE051, 19.6, 0);
        }
        else
        {
            Add("Win", 0xE05C, 11.25, 5.3, 1.25, accent: true);
            Add("Menu", 0xE05D, 12.5, 5.3, 1.25, accent: true);
            Add("Ctrl", 0xE01D, 13.75, 5.3, 1.25, accent: true);
            Add("Prt", 0xE037, 15.6, 0);
            Add("Scr", 0x46, 16.6, 0);
            Add("Pause", KeyStroke.PauseScanCode, 17.6, 0);
            Add("Ins", 0xE052, 15.6, 1.3);
            Add("Home", 0xE047, 16.6, 1.3);
            Add("PgUp", 0xE049, 17.6, 1.3);
            Add("Del", 0xE053, 15.6, 2.3);
            Add("End", 0xE04F, 16.6, 2.3);
            Add("PgDn", 0xE051, 17.6, 2.3);
            AddArrows(15.6);
        }

        if (numberPad)
        {
            double left = compact ? 16.6 : 19.2;
            if (mediaKeys)
            {
                Add("Mute", 0xE020, left, 0);
                Add("Vol−", 0xE02E, left + 1, 0);
                Add("Vol+", 0xE030, left + 2, 0);
                Add("Play", 0xE022, left + 3, 0);
            }

            Add("Num", 0x45, left, 1.3);
            Add("/", 0xE035, left + 1, 1.3);
            Add("*", 0x37, left + 2, 1.3);
            Add("−", 0x4A, left + 3, 1.3);
            Row(left, 2.3, 0x47, "7", "8", "9");
            Row(left, 3.3, 0x4B, "4", "5", "6");
            Add("+", 0x4E, left + 3, 2.3, height: 2, accent: true);
            Row(left, 4.3, 0x4F, "1", "2", "3");
            Add("0", 0x52, left, 5.3, 2);
            Add(".", 0x53, left + 2, 5.3);
            Add("↵", 0xE01C, left + 3, 4.3, height: 2, accent: true);
        }

        return keys.ToArray();

        void Add(string label, ushort scanCode, double x, double y, double width = 1, double height = 1, bool accent = false) =>
            keys.Add(new KeyboardKeyCap(label, scanCode, x, y, width, height, accent));

        void Row(double x, double y, ushort scanCode, params string[] labels)
        {
            foreach (string label in labels)
                Add(label, scanCode++, x++, y);
        }

        void AddArrows(double x)
        {
            Add("↑", 0xE048, x + 1, 4.3, accent: true);
            Add("←", 0xE04B, x, 5.3, accent: true);
            Add("↓", 0xE050, x + 1, 5.3, accent: true);
            Add("→", 0xE04D, x + 2, 5.3, accent: true);
        }
    }
}

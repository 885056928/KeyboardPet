namespace KeyboardPet;

internal enum KeyboardLayoutKind
{
    Tenkeyless87 = 87,
    Compact98 = 98,
    Full104 = 104,
    Full108 = 108
}

internal readonly record struct KeyboardKeyCap(string Label, double X, double Y, double Width, double Height, bool Accent);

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
        Add("Esc", 0, 0, accent: true);
        for (int index = 0; index < 12; index++)
        {
            double position = compact ? 1.35 + index : 2 + index + index / 4 * 0.5;
            Add($"F{index + 1}", position, 0);
        }

        // 用标准键宽描述 ANSI 主键区，紧凑布局压缩右 Shift 并将方向键嵌入底部。
        Row(0, 1.3, "~", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=");
        Add("⌫", 13, 1.3, 2, accent: true);
        Add("Tab", 0, 2.3, 1.5, accent: true);
        Row(1.5, 2.3, "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P", "[", "]");
        Add("\\", 13.5, 2.3, 1.5);
        Add("Caps", 0, 3.3, 1.75, accent: true);
        Row(1.75, 3.3, "A", "S", "D", "F", "G", "H", "J", "K", "L", ";", "'");
        Add("Enter", 12.75, 3.3, 2.25, accent: true);
        Add("Shift", 0, 4.3, 2.25, accent: true);
        Row(2.25, 4.3, "Z", "X", "C", "V", "B", "N", "M", ",", ".", "/");
        Add("Shift", 12.25, 4.3, compact ? 1.75 : 2.75, accent: true);
        Add("Ctrl", 0, 5.3, 1.25, accent: true);
        Add("Win", 1.25, 5.3, 1.25, accent: true);
        Add("Alt", 2.5, 5.3, 1.25, accent: true);
        Add("Space", 3.75, 5.3, 6.25, accent: true);
        Add("Alt", 10, 5.3, 1.25, accent: true);

        if (compact)
        {
            Add("Fn", 11.25, 5.3, accent: true);
            Add("Ctrl", 12.25, 5.3, accent: true);
            AddArrows(13.25);
            Row(16.6, 0, "Del", "Home", "PgUp", "PgDn");
        }
        else
        {
            Add("Win", 11.25, 5.3, 1.25, accent: true);
            Add("Menu", 12.5, 5.3, 1.25, accent: true);
            Add("Ctrl", 13.75, 5.3, 1.25, accent: true);
            Row(15.6, 0, "Prt", "Scr", "Pause");
            Row(15.6, 1.3, "Ins", "Home", "PgUp");
            Row(15.6, 2.3, "Del", "End", "PgDn");
            AddArrows(15.6);
        }

        if (numberPad)
        {
            double left = compact ? 16.6 : 19.2;
            if (mediaKeys)
                Row(left, 0, "Mute", "Vol−", "Vol+", "Play");
            Row(left, 1.3, "Num", "/", "*", "−");
            Row(left, 2.3, "7", "8", "9");
            Row(left, 3.3, "4", "5", "6");
            Add("+", left + 3, 2.3, height: 2, accent: true);
            Row(left, 4.3, "1", "2", "3");
            Add("0", left, 5.3, 2);
            Add(".", left + 2, 5.3);
            Add("↵", left + 3, 4.3, height: 2, accent: true);
        }

        return keys.ToArray();

        void Add(string label, double x, double y, double width = 1, double height = 1, bool accent = false) =>
            keys.Add(new KeyboardKeyCap(label, x, y, width, height, accent));

        void Row(double x, double y, params string[] labels)
        {
            foreach (string label in labels)
                Add(label, x++, y);
        }

        void AddArrows(double x)
        {
            Add("↑", x + 1, 4.3, accent: true);
            Add("←", x, 5.3, accent: true);
            Add("↓", x + 1, 5.3, accent: true);
            Add("→", x + 2, 5.3, accent: true);
        }
    }
}

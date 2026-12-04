using System.Windows.Input;

namespace KeyboardPet;

[Flags]
internal enum HotkeyModifiers : uint
{
    Alt = 0x0001,
    Control = 0x0002,
    Shift = 0x0004
}

internal readonly record struct HotkeyBinding(HotkeyGesture Gesture, bool Enabled);

internal readonly record struct HotkeyGesture(HotkeyModifiers Modifiers, Key TriggerKey)
{
    public bool IsValid()
    {
        const HotkeyModifiers required = HotkeyModifiers.Control | HotkeyModifiers.Alt;
        const HotkeyModifiers allowed = required | HotkeyModifiers.Shift;
        return (Modifiers & required) != 0 && (Modifiers & ~allowed) == 0 && IsSupportedKey(TriggerKey);
    }

    public static bool IsSupportedKey(Key key) =>
        key is (>= Key.A and <= Key.Z) or (>= Key.D0 and <= Key.D9) or (>= Key.F1 and <= Key.F11);

    public static string GetKeyLabel(Key key) =>
        key is >= Key.D0 and <= Key.D9 ? key.ToString()[1..] : key.ToString();

    public override string ToString()
    {
        var keys = new List<string>(4);
        if ((Modifiers & HotkeyModifiers.Control) != 0)
            keys.Add("Ctrl");
        if ((Modifiers & HotkeyModifiers.Alt) != 0)
            keys.Add("Alt");
        if ((Modifiers & HotkeyModifiers.Shift) != 0)
            keys.Add("Shift");

        keys.Add(GetKeyLabel(TriggerKey));
        return string.Join("+", keys);
    }
}

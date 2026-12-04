using System.Windows.Media;

namespace KeyboardPet;

internal sealed record CatPalette(string Id, string Name, uint Body, uint Head, uint LightFur, uint Eyes)
{
    public const string DefaultId = "ginger";

    private static readonly CatPalette[] Palettes =
    [
        new(DefaultId, "橘猫", 0xD98964, 0xF5B98D, 0xFFDBC1, 0x493343),
        new("black", "黑猫", 0x474254, 0x665E73, 0x9A8CA1, 0xF7D786),
        new("cream", "奶油猫", 0xCBA570, 0xF2DEAA, 0xFFF2D1, 0x405C81)
    ];

    public static IEnumerable<CatPalette> Available => Palettes;

    public static CatPalette Find(string? id) => Palettes.FirstOrDefault(palette => palette.Id == id) ?? Palettes[0];

    public static CatPalette Next(string id)
    {
        int index = Array.FindIndex(Palettes, palette => palette.Id == id);
        return Palettes[(index + 1) % Palettes.Length];
    }

    public void Apply(System.Windows.ResourceDictionary resources)
    {
        resources["CatBodyBrush"] = MakeBrush(Body);
        resources["CatHeadBrush"] = MakeBrush(Head);
        resources["CatLightFurBrush"] = MakeBrush(LightFur);
        resources["CatEyesBrush"] = MakeBrush(Eyes);
    }

    private static SolidColorBrush MakeBrush(uint rgb) =>
        new(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
}

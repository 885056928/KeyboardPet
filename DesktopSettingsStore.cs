using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows.Input;

namespace KeyboardPet;

internal sealed record DesktopSettings
{
    public const int DefaultRotationMinutes = 30;
    public const int DefaultSleepMinutes = 5;
    public const int MinimumIntervalMinutes = 1;
    public const int MaximumIntervalMinutes = 1440;

    public static readonly HotkeyGesture DefaultPauseSyncHotkey = new(HotkeyModifiers.Control | HotkeyModifiers.Alt, Key.F9);
    public static readonly HotkeyGesture DefaultPrivacyHotkey = new(HotkeyModifiers.Control | HotkeyModifiers.Alt, Key.F10);

    private readonly Dictionary<string, DisplayPosition> _positions = new();

    public int? Left { get; init; }

    public int? Top { get; init; }

    public Dictionary<string, DisplayPosition> Positions
    {
        get => _positions;
        init => _positions = value ?? new Dictionary<string, DisplayPosition>();
    }

    public bool ClickThrough { get; init; }

    public bool Topmost { get; init; } = true;

    public bool RealityMirror { get; init; }

    public bool PrivacyMode { get; init; }

    public bool InputSyncPaused { get; init; }

    public KeyboardLayoutKind KeyboardLayout { get; init; } = KeyboardLayoutMap.Default;

    public HotkeyGesture PauseSyncHotkey { get; init; } = DefaultPauseSyncHotkey;

    public bool PauseSyncHotkeyEnabled { get; init; } = true;

    public HotkeyGesture PrivacyHotkey { get; init; } = DefaultPrivacyHotkey;

    public bool PrivacyHotkeyEnabled { get; init; } = true;

    public string CatColor { get; init; } = CatPalette.DefaultId;

    public bool AutoRotation { get; init; }

    public bool HandoverAnimation { get; init; } = true;

    public int RotationMinutes { get; init; } = DefaultRotationMinutes;

    public bool AutoSleep { get; init; } = true;

    public int SleepMinutes { get; init; } = DefaultSleepMinutes;

    public static bool IsValidInterval(int minutes) =>
        minutes is >= MinimumIntervalMinutes and <= MaximumIntervalMinutes;
}

internal sealed class DesktopSettingsStore
{
    public DesktopSettingsStore()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KeyboardPet", "settings.json"))
    {
    }

    public DesktopSettingsStore(string path)
    {
        _path = Path.GetFullPath(path);
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _path;

    public DesktopSettings Load()
    {
        try
        {
            using var file = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            return JsonSerializer.Deserialize<DesktopSettings>(file) ?? new DesktopSettings();
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new DesktopSettings();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning("读取桌宠设置失败。{0}", exception.Message);
            return new DesktopSettings();
        }
    }

    public void Save(DesktopSettings settings)
    {
        string directory = Path.GetDirectoryName(_path)!;
        Directory.CreateDirectory(directory);
        string temporaryPath = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");

        try
        {
            // 先在同目录写完，再替换正式文件，避免下次启动读到写了一半的设置。
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(temporaryPath, _path, overwrite: true);
        }
        finally
        {
            try
            {
                File.Delete(temporaryPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Trace.TraceWarning("清理桌宠设置临时文件失败。{0}", exception.Message);
            }
        }
    }
}

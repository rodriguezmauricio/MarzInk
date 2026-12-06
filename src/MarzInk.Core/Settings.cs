using System.Text.Json;
using System.Text.Json.Serialization;

namespace MarzInk.Core;

/// <summary>Everything MarzInk remembers between runs. Saved as %AppData%\MarzInk\settings.json.</summary>
public sealed class InkSettings
{
    /// <summary>The global shortcut that opens Draw on screen. Empty: no shortcut (the tray icon still works).</summary>
    public string InkHotkey { get; set; } = Hotkey.InkDefault;

    /// <summary>Open frozen (a still of the screen) instead of live. The last choice.</summary>
    public bool InkFrozen { get; set; }

    /// <summary>Where a frame's words go. The last choice.</summary>
    public TextPlace InkTextPlace { get; set; } = TextPlace.Bottom;

    /// <summary>Which of <see cref="InkText.Tones"/> the words use (C cycles it). The last choice.</summary>
    public int InkTextTone { get; set; }

    /// <summary>Line size for the pen, highlighter and arrows (index into <see cref="ScreenInk.SizeNames"/>). The last choice.</summary>
    public int InkPenSize { get; set; } = ScreenInk.DefaultSize;

    /// <summary>The toolbar as a column on the left instead of a row at the top (V, or double-click its grip).</summary>
    public bool InkToolbarVertical { get; set; }

    /// <summary>The numbered tools in the order dragged on the bar (names of <see cref="InkTool"/>); keys 1 to 6 follow it.</summary>
    public List<string> InkToolOrder { get; set; } = ToolOrder.Names(ToolOrder.Default);

    /// <summary>Open the bar where it was last left: true yes, false no, null not asked yet (asked the first time it is moved).</summary>
    public bool? InkBarRemember { get; set; }

    /// <summary>Where the bar was last left (its top left, screen pixels); null: never moved.</summary>
    public int? InkBarX { get; set; }
    public int? InkBarY { get; set; }

    /// <summary>The bar folded down to the tool in use.</summary>
    public bool InkBarCollapsed { get; set; }

    /// <summary>The five colors (Shift+1 to 5), as "#RRGGBB". Empty or broken: the usual ones.</summary>
    public List<string> InkColors { get; set; } = ScreenInk.DefaultColors.ToList();

    /// <summary>The user's letter keys (action name to letter, see <see cref="KeyMap"/>); missing ones are the usual keys.</summary>
    public Dictionary<string, string> InkKeys { get; set; } = KeyMap.ToSaved(KeyMap.Defaults);

    /// <summary>Where Save puts pictures. Empty: Pictures\MarzInk.</summary>
    public string SaveFolder { get; set; } = "";

    /// <summary>The welcome card was shown once; it never shows again on its own.</summary>
    public bool Welcomed { get; set; }

    /// <summary>Settings that are safe to use: a valid shortcut, a known text place, a tone in range.</summary>
    public static InkSettings Sanitize(InkSettings s)
    {
        s.InkHotkey = Hotkey.Normalize(s.InkHotkey, Hotkey.InkDefault);
        s.InkTextPlace = InkText.ValidPlace(s.InkTextPlace);
        s.InkTextTone = InkText.ClampTone(s.InkTextTone);
        s.InkPenSize = ScreenInk.ClampSize(s.InkPenSize);
        s.SaveFolder = (s.SaveFolder ?? "").Trim();
        s.InkToolOrder = ToolOrder.Names(ToolOrder.Normalize(s.InkToolOrder));
        s.InkColors = ScreenInk.ValidColors(s.InkColors).ToList();
        // Keys saved before the text tool existed had T on the caption place. Text takes T now and the caption place X,
        // unless the user had already given T or X to something else.
        if (s.InkKeys is { } keys && !keys.ContainsKey(nameof(InkAction.Text)) && keys.TryGetValue(nameof(InkAction.TextPlace), out var place)
            && KeyMap.Letter(place) == 'T' && !keys.Values.Any(v => KeyMap.Letter(v) == 'X'))
            keys[nameof(InkAction.TextPlace)] = "X";
        s.InkKeys = KeyMap.ToSaved(KeyMap.Normalize(s.InkKeys));
        return s;
    }
}

/// <summary>Reads and writes <see cref="InkSettings"/> as JSON. A missing or broken file gives the defaults.</summary>
public sealed class SettingsStore
{
    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MarzInk");

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public SettingsStore(string? directory = null) => Directory = directory ?? DefaultDirectory;

    public string Directory { get; }
    public string FilePath => Path.Combine(Directory, "settings.json");

    public InkSettings Load()
    {
        try
        {
            if (File.Exists(FilePath) && JsonSerializer.Deserialize<InkSettings>(File.ReadAllText(FilePath), Json) is { } s)
                return InkSettings.Sanitize(s);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Settings unreadable, using defaults: {ex.Message}");
        }
        return new InkSettings();
    }

    public void Save(InkSettings settings)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, Json));
        File.Move(tmp, FilePath, overwrite: true);
    }
}

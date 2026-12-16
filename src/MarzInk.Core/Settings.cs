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
    public int InkTextTone { get; set; } = YellowTone;

    /// <summary>Yellow, the usual color of every tool since 7 Dec 2026 (his ask): tone 2 for frames and balloons, pen color 1.</summary>
    public const int YellowTone = 2, YellowColor = 1;

    /// <summary>The one-time move to yellow was done (older settings files had orange frames as the usual).</summary>
    public bool InkYellowDone { get; set; }

    /// <summary>Line size for the pen, highlighter and arrows (index into <see cref="ScreenInk.SizeNames"/>). The last choice.</summary>
    public int InkPenSize { get; set; } = ScreenInk.DefaultSize;

    /// <summary>The toolbar as a column on the left instead of a row at the top (V, or double-click its grip).</summary>
    public bool InkToolbarVertical { get; set; }

    /// <summary>The numbered tools in the order dragged on the bar (names of <see cref="InkTool"/>, with <see cref="ToolOrder.Break"/> between the two groups); keys 1 to 9 follow it. Only these sit on the bar; the rest are in <see cref="InkToolsInMore"/>.</summary>
    public List<string> InkToolOrder { get; set; } = ToolOrder.Names(ToolOrder.Default, ToolOrder.DefaultFirst);

    /// <summary>
    /// Tools kept off the bar, in the More menu (names of <see cref="InkTool"/>). Null: a settings file from before
    /// favorites (9 Dec 2026); <see cref="Sanitize"/> then keeps every tool the bar had, adds the circle, and puts only
    /// the newer tools in More.
    /// </summary>
    public List<string>? InkToolsInMore { get; set; }

    /// <summary>The settings of someone who never ran MarzInk: a short bar of favorites, the rest in More.</summary>
    public static InkSettings NewUser()
    {
        var s = new InkSettings();
        BarPresets.Apply(BarPresets.Essential, s);
        // Essential is the starting layout, but the first-open choice is still unanswered.
        s.InkBarPreset = null;
        return Sanitize(s);
    }

    /// <summary>Null until a bar is chosen; Custom after a chosen bar is edited by hand.</summary>
    public string? InkBarPreset { get; set; }

    /// <summary>Visible extras by name; null preserves every extra on an existing user's bar.</summary>
    public List<string>? InkBarExtras { get; set; }

    /// <summary>Visible color slots, not replacements for InkColors; null shows all six.</summary>
    public List<int>? InkBarColors { get; set; }

    /// <summary>Open the bar where it was last left: true yes, false no, null not asked yet (asked the first time it is moved).</summary>
    public bool? InkBarRemember { get; set; }

    /// <summary>Where the bar was last left (its top left, screen pixels); null: never moved.</summary>
    public int? InkBarX { get; set; }
    public int? InkBarY { get; set; }

    /// <summary>A short word under each icon on the bar (Pen, Marker, Arrow...). Off: icons only, a narrower bar.</summary>
    public bool InkBarLabels { get; set; } = true;

    /// <summary>The bar folded down to the tool in use.</summary>
    public bool InkBarCollapsed { get; set; }

    /// <summary>The six colors (Shift+1 to 6), as "#RRGGBB". Empty or broken: the usual ones.</summary>
    public List<string> InkColors { get; set; } = ScreenInk.DefaultColors.ToList();

    /// <summary>The candle pen's colors, "#RRGGBB": a candle that went up, one that went down. Broken: the usual green and red.</summary>
    public string InkCandleUp { get; set; } = Candles.DefaultUp;
    public string InkCandleDown { get; set; } = Candles.DefaultDown;

    /// <summary>Moving averages over candle lines (up to three; see <see cref="Averages"/>).</summary>
    public List<AverageSpec> InkCandleAverages { get; set; } = Averages.Defaults();

    /// <summary>How new candle charts are drawn (<see cref="ChartKind"/> name): the type last picked on a chart's right-click menu.</summary>
    public string InkChartKind { get; set; } = nameof(ChartKind.Candles);

    /// <summary>Candle patterns he saved from his own lines (Pattern menu > Save my last candle line).</summary>
    public List<SavedPattern> InkCandlePatterns { get; set; } = new();

    /// <summary>The user's letter keys (action name to letter, see <see cref="KeyMap"/>); missing ones are the usual keys.</summary>
    public Dictionary<string, string> InkKeys { get; set; } = KeyMap.ToSaved(KeyMap.Defaults);

    /// <summary>A rough pen stroke held still for half a second becomes a clean line, circle or arrow (his pick, 9 Dec 2026).</summary>
    public bool InkHoldToSnap { get; set; } = true;

    /// <summary>The last copies show under the bar when the pen opens on an empty screen, one click to open one again (his ask, 9 Dec 2026).</summary>
    public bool InkShowRecent { get; set; } = true;

    /// <summary>Every copy also goes into the save folder as a PNG, so none is lost after the last 10 (his choice, 7 Dec 2026).</summary>
    public bool InkSaveEveryCopy { get; set; } = true;

    /// <summary>
    /// Win+Shift+S opens MarzInk's snip instead of Windows' Snipping Tool (his pick, 10 Dec 2026). Off until turned on;
    /// holding S for a second still opens the Snipping Tool.
    /// </summary>
    public bool SnipTakeover { get; set; }

    /// <summary>The snip mode used last (<see cref="Core.SnipMode"/> name): the bar opens on it, as the Snipping Tool does.</summary>
    public string SnipMode { get; set; } = nameof(Core.SnipMode.Area);

    /// <summary>Where Save puts pictures. Empty: Pictures\MarzInk.</summary>
    public string SaveFolder { get; set; } = "";

    /// <summary>The welcome card was shown once; it never shows again on its own.</summary>
    public bool Welcomed { get; set; }

    /// <summary>Settings that are safe to use: a valid shortcut, a known text place, a tone in range.</summary>
    public static InkSettings Sanitize(InkSettings s)
    {
        s.InkHotkey = Hotkey.Normalize(s.InkHotkey, Hotkey.InkDefault);
        s.InkTextPlace = InkText.ValidPlace(s.InkTextPlace);
        if (!s.InkYellowDone)
        {
            s.InkTextTone = YellowTone; // once: the old usual (orange) becomes yellow; later choices stay
            s.InkYellowDone = true;
        }
        s.InkTextTone = InkText.ClampTone(s.InkTextTone);
        s.InkPenSize = ScreenInk.ClampSize(s.InkPenSize);
        s.SaveFolder = (s.SaveFolder ?? "").Trim();
        s.SnipMode = Snip.ParseMode(s.SnipMode).ToString();
        if (s.InkToolsInMore == null)
        {
            // Once, the first time favorites run: the bar keeps all it had, the circle joins the shapes (he asked for
            // it), and only the tools newer than favorites wait in More.
            var (old, oldFirst) = ToolOrder.Layout(s.InkToolOrder);
            s.InkToolOrder = ToolOrder.Names(old.Append(InkTool.Circle), oldFirst);
            s.InkToolsInMore = ToolOrder.Names(ToolOrder.StartInMore);
        }
        var (order, first, more) = ToolOrder.Arrange(s.InkToolOrder, s.InkToolsInMore);
        s.InkToolOrder = ToolOrder.Names(order, first);
        s.InkToolsInMore = ToolOrder.Names(more);
        s.InkColors = ScreenInk.ValidColors(s.InkColors).ToList();
        s.InkBarColors = s.InkBarColors?.Where(i => i >= 0 && i < ScreenInk.DefaultColors.Length).Distinct().ToList();
        s.InkBarExtras = s.InkBarExtras?.Where(n => Enum.TryParse<BarExtra>(n, true, out var e) && Enum.IsDefined(e))
            .Select(n => Enum.Parse<BarExtra>(n, true).ToString()).Distinct().ToList();
        s.InkCandleUp = ScreenInk.IsHex(s.InkCandleUp) ? s.InkCandleUp.Trim().ToUpperInvariant() : Candles.DefaultUp;
        s.InkCandlePatterns = (s.InkCandlePatterns ?? new()).Where(p => CandlePatterns.Load(p) != null).Take(50).ToList();
        s.InkCandleDown = ScreenInk.IsHex(s.InkCandleDown) ? s.InkCandleDown.Trim().ToUpperInvariant() : Candles.DefaultDown;
        s.InkKeys = KeyMap.ToSaved(KeyMap.Normalize(s.InkKeys));
        s.InkCandleAverages = Averages.Sanitize(s.InkCandleAverages);
        s.InkChartKind = Charts.Parse(s.InkChartKind).ToString();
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
        return InkSettings.NewUser();
    }

    public void Save(InkSettings settings)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, Json));
        File.Move(tmp, FilePath, overwrite: true);
    }
}

namespace MarzInk.Core;

/// <summary>What the pointer does in Draw on screen.</summary>
public enum InkTool { Pen, Highlighter, Select, Balloon, Frame, Pick, Arrow, Note, Text, Candles, Circle, Line, Steps, PathArrow, PathBubble, Eraser }

/// <summary>The pure parts of Draw on screen: colors, widths, and turning a drag into a pixel rectangle.</summary>
public static class ScreenInk
{
    /// <summary>Pen colors on the toolbar, Shift+1 to Shift+6: red, amber, green, blue, cream, black. Bright enough to read on any app,
    /// soft enough to sit with the graphite toolbar; black for light pages (his ask, 11 Dec 2026). A saved list of five
    /// gets black as the sixth.</summary>
    public static readonly string[] DefaultColors = { "#E5484D", "#E2A93B", "#46C97E", "#4C8DF6", "#F5EFE1", "#141414" };

    /// <summary>The colors in use: the usual ones, or the user's own (see <see cref="UseColors"/>).</summary>
    public static string[] Colors { get; private set; } = DefaultColors.ToArray();

    /// <summary>Takes the user's colors; anything not a "#RRGGBB" keeps the usual color in its place.</summary>
    public static void UseColors(IEnumerable<string>? colors) => Colors = ValidColors(colors);

    /// <summary>Six "#RRGGBB" colors (upper case): each saved one that is valid, else the usual one in that place.</summary>
    public static string[] ValidColors(IEnumerable<string>? colors)
    {
        var given = (colors ?? Array.Empty<string>()).ToList();
        var result = DefaultColors.ToArray();
        for (int i = 0; i < result.Length && i < given.Count; i++)
            if (IsHex(given[i])) result[i] = given[i].Trim().ToUpperInvariant();
        return result;
    }

    public static bool IsHex(string? text) =>
        text is { } t && t.Trim() is { Length: 7 } h && h[0] == '#' && h.Skip(1).All(Uri.IsHexDigit);

    public const double PenWidth = 3.5, HighlighterWidth = 18;

    public static int ClampColor(int index) => Math.Clamp(index, 0, Colors.Length - 1);

    /// <summary>A color too dark to see on the graphite bar without a lighter ring around its dot.</summary>
    public static bool IsDark(string hex)
    {
        if (!IsHex(hex)) return false;
        var h = hex.Trim();
        int r = Convert.ToInt32(h.Substring(1, 2), 16), g = Convert.ToInt32(h.Substring(3, 2), 16), b = Convert.ToInt32(h.Substring(5, 2), 16);
        return 0.299 * r + 0.587 * g + 0.114 * b < 60;
    }

    /// <summary>Line sizes on the toolbar (W cycles them): thin, medium (the old pen), thick.</summary>
    public static readonly string[] SizeNames = { "Thin", "Medium", "Thick" };
    private static readonly double[] SizeScale = { 0.6, 1.0, 1.8 };
    public const int DefaultSize = 1;

    public static int ClampSize(int size) => Math.Clamp(size, 0, SizeScale.Length - 1);
    public static int NextSize(int size) => (ClampSize(size) + 1) % SizeScale.Length;

    /// <summary>The pen's (and arrow's) line width at a size.</summary>
    public static double PenWidthAt(int size) => PenWidth * SizeScale[ClampSize(size)];

    /// <summary>The highlighter's band height at a size.</summary>
    public static double HighlighterWidthAt(int size) => HighlighterWidth * SizeScale[ClampSize(size)];

    /// <summary>
    /// Where a saved picture goes: "MarzInk 2026-12-02 13.05.22.png" in <paramref name="folder"/>, with " (2)", " (3)"...
    /// when that name is taken (<paramref name="exists"/> says whether a path is taken).
    /// </summary>
    public static string SavePath(string folder, DateTime when, Func<string, bool> exists)
    {
        var stem = $"MarzInk {when:yyyy-MM-dd HH.mm.ss}";
        var path = Path.Combine(folder, stem + ".png");
        for (int n = 2; exists(path); n++) path = Path.Combine(folder, $"{stem} ({n}).png");
        return path;
    }

    /// <summary>
    /// A folder as a person reads it: "Pictures\MarzInk" when it is inside <paramref name="pictures"/> (or the same),
    /// else the whole path. Shown after Save so he knows where the picture went (his ask, 7 Dec 2026).
    /// </summary>
    public static string FriendlyFolder(string folder, string pictures)
    {
        folder = folder.TrimEnd('\\', '/');
        pictures = (pictures ?? "").TrimEnd('\\', '/');
        if (pictures.Length > 0 && folder.StartsWith(pictures, StringComparison.OrdinalIgnoreCase)
            && (folder.Length == pictures.Length || folder[pictures.Length] is '\\' or '/'))
            return "Pictures" + folder[pictures.Length..];
        return folder;
    }

    /// <summary>Drags smaller than this (in pixels, either side) are treated as a click, not a selection.</summary>
    public const int MinSelection = 4;

    /// <summary>
    /// The screen pixels a drag from (x1, y1) to (x2, y2) covers, in either direction. Points are in WPF units
    /// relative to the screen's top left, <paramref name="scale"/> is its DPI / 96, and the result is clamped to a
    /// <paramref name="widthPx"/> x <paramref name="heightPx"/> screen. Null when it's too small to be meant.
    /// </summary>
    public static RectI? Selection(double x1, double y1, double x2, double y2, double scale, int widthPx, int heightPx)
    {
        int left = Clamp(Math.Min(x1, x2) * scale, widthPx), right = Clamp(Math.Max(x1, x2) * scale, widthPx);
        int top = Clamp(Math.Min(y1, y2) * scale, heightPx), bottom = Clamp(Math.Max(y1, y2) * scale, heightPx);
        if (right - left < MinSelection || bottom - top < MinSelection) return null;
        return new RectI(left, top, right - left, bottom - top);
    }

    /// <summary>
    /// The screen pixel a point (WPF units from the screen's top left) is inside, kept on a
    /// <paramref name="widthPx"/> x <paramref name="heightPx"/> screen.
    /// </summary>
    public static (int X, int Y) PixelAt(double x, double y, double scale, int widthPx, int heightPx) =>
        ((int)Math.Clamp(Math.Floor(x * scale), 0, widthPx - 1), (int)Math.Clamp(Math.Floor(y * scale), 0, heightPx - 1));

    /// <summary>Pick color's zoom box shows this many screen pixels each way; odd, so one is in the middle.</summary>
    public const int LoupePixels = 15;

    /// <summary>
    /// The pixels to read for the zoom box around pixel (<paramref name="x"/>, <paramref name="y"/>): the part of the
    /// <see cref="LoupePixels"/> square that is on the screen, and where that part starts inside the square.
    /// </summary>
    public static (RectI Source, int Left, int Top) LoupeSource(int x, int y, int widthPx, int heightPx)
    {
        int half = LoupePixels / 2, x0 = x - half, y0 = y - half;
        int left = Math.Max(0, x0), top = Math.Max(0, y0);
        int right = Math.Min(widthPx, x0 + LoupePixels), bottom = Math.Min(heightPx, y0 + LoupePixels);
        return (new RectI(left, top, right - left, bottom - top), left - x0, top - y0);
    }

    /// <summary>
    /// Where the zoom box goes: <paramref name="gap"/> to the right of and below the pointer, on the other side of it
    /// where there is no room, and never off the layer's left or top. All in the same units.
    /// </summary>
    public static (double X, double Y) LoupeSpot(double pointerX, double pointerY, double width, double height,
        double layerWidth, double layerHeight, double gap)
    {
        double x = pointerX + gap + width <= layerWidth ? pointerX + gap : pointerX - gap - width;
        double y = pointerY + gap + height <= layerHeight ? pointerY + gap : pointerY - gap - height;
        return (Math.Max(0, x), Math.Max(0, y));
    }

    /// <summary>A color as the code that gets copied: #RRGGBB in capitals.</summary>
    public static string Hex(byte r, byte g, byte b) => $"#{r:X2}{g:X2}{b:X2}";

    private static int Clamp(double v, int max) => (int)Math.Round(Math.Clamp(v, 0, max));
}

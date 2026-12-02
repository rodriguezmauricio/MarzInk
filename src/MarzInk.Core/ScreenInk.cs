namespace MarzInk.Core;

/// <summary>What the pointer does in Draw on screen.</summary>
public enum InkTool { Pen, Highlighter, Select, Balloon, Frame, Pick, Arrow, Note }

/// <summary>The pure parts of Draw on screen: colors, widths, and turning a drag into a pixel rectangle.</summary>
public static class ScreenInk
{
    /// <summary>Pen colors on the toolbar, Shift+1 to Shift+5: red, yellow, green, blue, white.</summary>
    public static readonly string[] Colors = { "#E81123", "#FFB900", "#16C60C", "#0078D4", "#FFFFFF" };

    public const double PenWidth = 3.5, HighlighterWidth = 18;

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

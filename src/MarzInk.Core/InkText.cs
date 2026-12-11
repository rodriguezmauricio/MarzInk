namespace MarzInk.Core;

/// <summary>Where a frame's caption goes, chosen on Draw on screen's toolbar (T cycles through them).</summary>
public enum TextPlace
{
    /// <summary>Under the frame, or above it when there is no room below. What frames always did.</summary>
    Bottom,
    /// <summary>Above the frame, or below it when there is no room above.</summary>
    Top,
    /// <summary>Beside the frame, on its right or else its left; under or above when neither side has room.</summary>
    Outside,
    /// <summary>On the marked area, in its middle.</summary>
    Inside,
    /// <summary>In the middle of the screen, whatever the frame is.</summary>
    Center,
}

/// <summary>
/// Colors for the words in Draw on screen's captions and balloons: cream (the usual) or one of the pen colors, always
/// drawn lightened just enough to read on the graphite behind them.
/// </summary>
public static class InkText
{
    public const string Graphite = "#191B1D", Cream = "#F5EFE1";

    /// <summary>A text color's lowest contrast against its background (the WCAG level for body text).</summary>
    public const double MinContrast = 4.5;

    /// <summary>The choices: cream first, then the pen colors in their order.</summary>
    public static string[] Tones => new[] { Cream }.Concat(ScreenInk.Colors).ToArray();

    public static TextPlace NextPlace(TextPlace place) => (TextPlace)(((int)place + 1) % Enum.GetValues<TextPlace>().Length);

    public static TextPlace ValidPlace(TextPlace place) => Enum.IsDefined(place) ? place : TextPlace.Bottom;

    public static int NextTone(int tone) => (ClampTone(tone) + 1) % Tones.Length;

    public static int ClampTone(int tone) => Math.Clamp(tone, 0, Tones.Length - 1);

    public static string Name(TextPlace place) => place switch
    {
        TextPlace.Bottom => "Bottom",
        TextPlace.Top => "Top",
        TextPlace.Outside => "Outside",
        TextPlace.Inside => "Inside",
        _ => "Center",
    };

    /// <summary>One phrase for a tooltip.</summary>
    public static string Describe(TextPlace place) => place switch
    {
        TextPlace.Bottom => "under the frame (above it when there is no room)",
        TextPlace.Top => "above the frame (under it when there is no room)",
        TextPlace.Outside => "beside the frame, on its right or left",
        TextPlace.Inside => "on the marked area, in its middle",
        _ => "in the middle of the screen",
    };

    /// <summary>The color's channels from "#RRGGBB".</summary>
    public static (byte R, byte G, byte B) Parse(string hex) =>
        (Convert.ToByte(hex.Substring(1, 2), 16), Convert.ToByte(hex.Substring(3, 2), 16), Convert.ToByte(hex.Substring(5, 2), 16));

    /// <summary>The color <paramref name="t"/> (0 to 1) of the way from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static string Mix(string from, string to, double t)
    {
        var (r1, g1, b1) = Parse(from);
        var (r2, g2, b2) = Parse(to);
        byte M(byte a, byte b) => (byte)Math.Round(a + (b - a) * Math.Clamp(t, 0, 1));
        return ScreenInk.Hex(M(r1, r2), M(g1, g2), M(b1, b2));
    }

    /// <summary>Relative luminance, 0 (black) to 1 (white).</summary>
    public static double Luminance(string hex)
    {
        var (r, g, b) = Parse(hex);
        static double Linear(byte c)
        {
            double v = c / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);
    }

    /// <summary>How far apart two colors read: 1 (the same) to 21 (black on white).</summary>
    public static double Contrast(string a, string b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>
    /// The text color to draw for a chosen one: the same hue, mixed in small steps toward white (on a dark
    /// <paramref name="ground"/>, graphite by default) or toward black (on a light one) until it reads. A color that
    /// already reads is kept as it is.
    /// </summary>
    public static string Readable(string hex, string ground = Graphite)
    {
        var toward = Luminance(ground) > 0.18 ? "#000000" : "#FFFFFF";
        for (int step = 0; step <= 20; step++)
        {
            var shade = Mix(hex, toward, step * 0.05);
            if (Contrast(shade, ground) >= MinContrast) return shade;
        }
        return toward;
    }

    /// <summary>The usual orange of frames and balloons (tone 0: orange line, graphite box, cream words).</summary>
    public const string Orange = "#FF5B1F";

    /// <summary>
    /// The color a frame or balloon is painted in for tone <paramref name="tone"/>: orange for the usual look (0), else
    /// the pen color (its line, and the box its words sit on).
    /// </summary>
    public static string NoteColor(int tone) => ClampTone(tone) == 0 ? Orange : Tones[ClampTone(tone)];

    /// <summary>Graphite or cream, whichever reads better on <paramref name="ground"/>: dark words on a light color and the other way round.</summary>
    public static string OnColor(string ground) => Contrast(Graphite, ground) >= Contrast(Cream, ground) ? Graphite : Cream;

    /// <summary>
    /// The box a frame's caption or a balloon's words sit on, for tone <paramref name="tone"/>: graphite for the usual
    /// look, else the note's color, nudged lighter or darker in small steps only as far as its words need to read.
    /// </summary>
    public static string BoxColor(int tone)
    {
        if (ClampTone(tone) == 0) return Graphite;
        return BackFor(NoteColor(tone));
    }

    /// <summary><paramref name="color"/> as a box behind words, nudged lighter or darker only as far as <see cref="OnColor"/> words need to read.</summary>
    public static string BackFor(string color)
    {
        var words = OnColor(color);
        var away = words == Graphite ? "#FFFFFF" : "#000000";
        for (int step = 0; step <= 20; step++)
        {
            var shade = Mix(color, away, step * 0.05);
            if (Contrast(words, shade) >= MinContrast) return shade;
        }
        return away;
    }

    /// <summary>The words on <see cref="BoxColor"/>: cream on graphite for the usual look, else dark or light by contrast.</summary>
    public static string WordsOn(int tone) => ClampTone(tone) == 0 ? Cream : OnColor(NoteColor(tone));

    /// <summary>The words of tone <paramref name="tone"/> as drawn on graphite.</summary>
    public static string Shown(int tone) => Readable(Tones[ClampTone(tone)]);

    /// <summary>A tone's name for a tooltip: cream, then the pen colors in their order.</summary>
    public static string ToneName(int tone) => ClampTone(tone) switch
    {
        0 => "Orange",
        1 => "Red",
        2 => "Yellow",
        3 => "Green",
        4 => "Blue",
        5 => "White",
        _ => "Black",
    };

    /// <summary>Room between a text box and the strip of choices that floats by it, and between the strip and the screen's edge.</summary>
    public const double StripGap = 6;

    /// <summary>
    /// Where the small strip of choices (caption place, text color) goes for the text box at <paramref name="box"/>,
    /// while it is typed in: just under it, lined up with its left edge, or just above it when
    /// <paramref name="preferAbove"/> (a caption above its frame, a balloon pointing down) or when there is no room
    /// below. Kept on screen sideways. It never covers the box: when the box leaves no room above or below, the strip
    /// goes beside it, and only when that fails too does it sit on the box's lower edge.
    /// </summary>
    public static (double X, double Y) StripAt(BalloonRect box, double width, double height, double screenWidth, double screenHeight, bool preferAbove = false)
    {
        double below = box.Bottom + StripGap, above = box.Y - StripGap - height;
        bool fitsBelow = below + height <= screenHeight - StripGap, fitsAbove = above >= StripGap;
        double x = Math.Max(StripGap, Math.Min(box.X, screenWidth - StripGap - width));
        if (preferAbove ? fitsAbove : !fitsBelow && fitsAbove) return (x, above);
        if (fitsBelow) return (x, below);
        if (fitsAbove) return (x, above);
        double y = Math.Max(StripGap, Math.Min(box.Bottom - height, screenHeight - StripGap - height));
        if (box.Right + StripGap + width <= screenWidth - StripGap) return (box.Right + StripGap, y);
        if (box.X - StripGap - width >= StripGap) return (box.X - StripGap - width, y);
        return (x, y);
    }
}

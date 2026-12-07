namespace MarzInk.Core;

/// <summary>How a text's words line up.</summary>
public enum TextAlign { Left, Center, Right }

/// <summary>
/// The look of one text made with Draw on screen's text tool: a title or plain text, bold, italic, underlined, lined up
/// left, center or right, on a back in its own color (the usual since 7 Dec 2026, with black or cream words), a white one
/// or a black one. Saved in the history as one short word list ("title bold center ink"); no back word means white.
/// </summary>
public readonly record struct TextLook(bool Title = false, bool Bold = false, bool Italic = false, bool Underline = false, TextAlign Align = TextAlign.Left, bool Dark = false, bool Ink = false)
{
    public override string ToString()
    {
        var words = new List<string>();
        if (Title) words.Add("title");
        if (Bold) words.Add("bold");
        if (Italic) words.Add("italic");
        if (Underline) words.Add("underline");
        if (Align != TextAlign.Left) words.Add(Align.ToString().ToLowerInvariant());
        if (Dark) words.Add("dark");
        if (Ink) words.Add("ink");
        return string.Join(' ', words);
    }

    /// <summary>Reads <see cref="ToString"/> back; unknown words are skipped.</summary>
    public static TextLook Parse(string? text)
    {
        var look = new TextLook();
        foreach (var word in (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            look = word.ToLowerInvariant() switch
            {
                "title" => look with { Title = true },
                "bold" => look with { Bold = true },
                "italic" => look with { Italic = true },
                "underline" => look with { Underline = true },
                "center" => look with { Align = TextAlign.Center },
                "right" => look with { Align = TextAlign.Right },
                "dark" => look with { Dark = true },
                "ink" => look with { Ink = true },
                _ => look,
            };
        }
        return look;
    }
}

/// <summary>The pure geometry of Draw on screen's texts: a click types plain words, a drag makes a box behind them.</summary>
public static class TextLabels
{
    public const double BodySize = 20, TitleSize = 34;

    /// <summary>Room inside a box around its words.</summary>
    public const double Pad = 12;

    /// <summary>A drag shorter than this (either way) is a click: plain words, no box.</summary>
    public const double MinBox = 24;

    /// <summary>A box is never narrower than this, so a few words fit.</summary>
    public const double MinBoxWidth = 80;

    /// <summary>Plain words wrap at this width (or the screen's edge, if nearer).</summary>
    public const double PlainWidth = 720;

    /// <summary>The box's alpha: the screen shows through it a little.</summary>
    public const byte BoxAlpha = 0xC8;

    /// <summary>The white a text sits on (its box, or the edge around plain words) unless it is set to black.</summary>
    public const string Paper = "#F7F7F4";

    /// <summary>The look a new text starts with: a back in the pen color, dark or light words by contrast (his ask, 7 Dec 2026).</summary>
    public static readonly TextLook Usual = new(Ink: true);

    /// <summary>
    /// The color behind a text in pen color <paramref name="hex"/>: that color (nudged only as far as its words need to
    /// read) for <see cref="TextLook.Ink"/>, graphite for <see cref="TextLook.Dark"/>, else white.
    /// </summary>
    public static string Ground(TextLook look, string hex = Paper) =>
        look.Ink ? InkText.BackFor(hex) : look.Dark ? InkText.Graphite : Paper;

    /// <summary>The words' color for pen color <paramref name="hex"/>: black or cream on its own color, else the same hue made to read on the back.</summary>
    public static string Words(string hex, TextLook look) =>
        look.Ink ? InkText.OnColor(hex) : InkText.Readable(hex, Ground(look));

    /// <summary>The back button's next choice: its own color, then white, then black, then its own color again.</summary>
    public static TextLook NextBack(TextLook look) =>
        look.Ink ? look with { Ink = false, Dark = false } : look.Dark ? look with { Dark = false, Ink = true } : look with { Dark = true };

    public static double FontSize(TextLook look) => look.Title ? TitleSize : BodySize;

    /// <summary>Whether a press dragged from <paramref name="a"/> to <paramref name="b"/> makes a box (else plain words).</summary>
    public static bool IsBox(BalloonPoint a, BalloonPoint b) => Math.Abs(b.X - a.X) >= MinBox || Math.Abs(b.Y - a.Y) >= MinBox;

    /// <summary>The box dragged out, kept on the screen and at least <see cref="MinBoxWidth"/> wide.</summary>
    public static BalloonRect Box(BalloonPoint a, BalloonPoint b, double screenWidth, double screenHeight)
    {
        double x = Math.Clamp(Math.Min(a.X, b.X), 0, Math.Max(0, screenWidth - MinBoxWidth));
        double y = Math.Clamp(Math.Min(a.Y, b.Y), 0, screenHeight);
        double w = Math.Max(MinBoxWidth, Math.Abs(b.X - a.X));
        w = Math.Min(w, screenWidth - x);
        double h = Math.Max(0, Math.Min(Math.Abs(b.Y - a.Y), screenHeight - y));
        return new BalloonRect(x, y, w, h);
    }

    /// <summary>Where plain words wrap when typed at <paramref name="x"/>: at <see cref="PlainWidth"/> or before the screen's edge.</summary>
    public static double WrapWidth(double x, double screenWidth) => Math.Max(MinBoxWidth, Math.Min(PlainWidth, screenWidth - x - Pad));

    /// <summary>A box grows taller with its words, never shorter than it was dragged.</summary>
    public static double BoxHeight(double dragged, double wordsHeight) => Math.Max(dragged, wordsHeight + 2 * Pad);
}

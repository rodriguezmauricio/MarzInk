namespace MarzInk.Core;

/// <summary>The pure layout of Draw on screen's sticky notes: a square paper card that grows with its words.</summary>
public static class Stickies
{
    /// <summary>The card is a square of at least this side; its words may grow it, a step at a time, up to the largest.</summary>
    public const double MinSide = 168, MaxSide = 336, Step = 12;

    /// <summary>Room between the card's edge and its words. The top leaves room for the number badge, the bottom for the folded corner.</summary>
    public const double PadX = 16, PadTop = 26, PadBottom = 24;

    public const double FontSize = 16, Fold = 22;

    /// <summary>Paper colors, one for each pen color (Shift+1 to Shift+6): salmon, yellow, mint, sky, white, and a light
    /// grey for black (a black paper would hide the dark words).</summary>
    public static readonly string[] Papers = { "#F4A59E", "#FFE27A", "#B6E6A6", "#A8D5F2", "#F8F4EA", "#D9D6CE" };

    /// <summary>The ink on every card: dark enough for each paper above.</summary>
    public const string InkColor = "#2B2A26";

    public static string Paper(int color) => Papers[Math.Clamp(color, 0, Papers.Length - 1)];

    public static double TextWidth(double side) => side - 2 * PadX;

    /// <summary>
    /// The card's size for words that need <paramref name="heightFor"/>(text width) high: the smallest square they fit
    /// in. Words too long for the largest square make it taller instead, so the card is never cut off.
    /// </summary>
    public static (double Width, double Height) Size(Func<double, double> heightFor)
    {
        for (double side = MinSide; side <= MaxSide; side += Step)
            if (heightFor(TextWidth(side)) <= side - PadTop - PadBottom) return (side, side);
        return (MaxSide, Math.Max(MaxSide, heightFor(TextWidth(MaxSide)) + PadTop + PadBottom));
    }

    /// <summary>A card centered on <paramref name="at"/>, kept on screen (with room for its badge and cross).</summary>
    public static BalloonRect Place(BalloonPoint at, double width, double height, double screenWidth, double screenHeight) =>
        Balloons.Clamp(new BalloonRect(at.X - width / 2, at.Y - height / 2, width, height), screenWidth, screenHeight);

    /// <summary>The same top left corner at a new size; moved back on screen if it grew past the edge.</summary>
    public static BalloonRect Resize(BalloonRect card, double width, double height, double screenWidth, double screenHeight) =>
        Balloons.Clamp(new BalloonRect(card.X, card.Y, width, height), screenWidth, screenHeight);
}

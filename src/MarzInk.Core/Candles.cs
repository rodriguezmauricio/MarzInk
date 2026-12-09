namespace MarzInk.Core;

/// <summary>One candle as drawn: its middle, where it opens and closes, its wick's top and bottom, and its body's width (screen units, y down).</summary>
public readonly record struct Candle(double X, double Open, double Close, double High, double Low, double Width)
{
    /// <summary>Price went up: on screen the close is higher (a smaller y) than the open.</summary>
    public bool Up => Close <= Open;
}

/// <summary>
/// The candle pen (his ask, 7 Dec 2026): a dragged line becomes candlesticks that follow it, each opening exactly where the last
/// closed (no gaps, like a day-trade chart), now and then one going the other way, with wicks above and below. Made-up candles to explain an idea on screen, not real prices. Pure: the same
/// line always gives the same candles, so a redraw never shuffles them.
/// </summary>
public static class Candles
{
    /// <summary>Green for a candle that went up, red for one that went down, as on every chart.</summary>
    public const string DefaultUp = "#2FBF71", DefaultDown = "#E5484D";

    /// <summary>The colors in use: the usual ones, or the user's own from Settings.</summary>
    public static string UpColor { get; private set; } = DefaultUp;
    public static string DownColor { get; private set; } = DefaultDown;

    /// <summary>Takes the user's two colors; one that is not "#RRGGBB" keeps the usual one.</summary>
    public static void UseColors(string? up, string? down)
    {
        UpColor = ScreenInk.IsHex(up) ? up!.Trim().ToUpperInvariant() : DefaultUp;
        DownColor = ScreenInk.IsHex(down) ? down!.Trim().ToUpperInvariant() : DefaultDown;
    }

    /// <summary>About how often a candle goes against the line (a pullback): one in four or so.</summary>
    public const double PullbackShare = 0.27;

    /// <summary>The spacing the candles had first (7 Dec 2026); bodies keep their width from it.</summary>
    private static double FirstSpacing(double lineWidth) => Math.Clamp(10 + lineWidth * 2.5, 12, 40);

    /// <summary>
    /// Room between candle middles for line size <paramref name="lineWidth"/> (the pen's width): a quarter more than at
    /// first (his ask, 9 Dec 2026: a little more space between them), so the gap between bodies grows by about two thirds.
    /// </summary>
    public static double Spacing(double lineWidth) => FirstSpacing(lineWidth) * 1.25;

    /// <summary>A candle body's width: as it was before the wider spacing, about half the spacing now.</summary>
    public static double BodyWidth(double lineWidth) => FirstSpacing(lineWidth) * 0.62;

    /// <summary>
    /// The candles along <paramref name="path"/> (the dragged points, in order): one each <see cref="Spacing"/> of
    /// sideways travel, each closing near the line's height there. Fewer than two candles' worth of line: none yet.
    /// </summary>
    /// <param name="seed">The chart's own seed (see <see cref="SeedOf"/>), so an adjusted line keeps its candles; null: from the first point.</param>
    public static List<Candle> Along(IReadOnlyList<(double X, double Y)> path, double lineWidth, uint? seed = null)
    {
        var result = new List<Candle>();
        if (path.Count < 2) return result;
        double step = Spacing(lineWidth), body = BodyWidth(lineWidth);
        // Walk the line by its length, so a line drawn back over itself or straight up still makes candles.
        var marks = new List<(double X, double Y)>();
        double carried = 0;
        marks.Add(path[0]);
        for (int i = 1; i < path.Count; i++)
        {
            var (ax, ay) = path[i - 1];
            var (bx, by) = path[i];
            double len = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            if (len <= 0) continue;
            double at = step - carried;
            while (at <= len)
            {
                double t = at / len;
                marks.Add((ax + (bx - ax) * t, ay + (by - ay) * t));
                at += step;
            }
            carried = len - (at - step);
        }
        if (marks.Count < 2) return result;
        uint noise = seed ?? SeedOf(path[0]);
        double open = marks[0].Y;
        bool pulledBack = false;
        for (int i = 1; i < marks.Count; i++)
        {
            var (x, y) = marks[i];
            double toward = y - open;
            double close;
            // Like a day-trade chart (his ask): now and then one candle goes the other way, a small pullback, and the
            // next one catches up with the line. Never two in a row, so the trend he drew still reads.
            if (!pulledBack && i > 1 && i < marks.Count - 1 && Math.Abs(toward) > 2 && Noise(ref noise) < PullbackShare)
            {
                close = open - Math.Sign(toward) * (step * (0.25 + 0.35 * Noise(ref noise)) + Math.Abs(toward) * 0.2);
                pulledBack = true;
            }
            else
            {
                close = y + (Noise(ref noise) - 0.5) * step * 0.5;
                pulledBack = false;
            }
            if (Math.Abs(close - open) < 1.5) close = open + (Noise(ref noise) < 0.5 ? -1.5 : 1.5); // never a flat nothing
            double move = Math.Abs(close - open);
            double above = 2 + Noise(ref noise) * (move * 0.45 + step * 0.35);
            double below = 2 + Noise(ref noise) * (move * 0.45 + step * 0.35);
            double x0 = x - step / 2; // the candle sits in the middle of the piece of line it stands for
            result.Add(new Candle(x0, open, close, Math.Min(open, close) - above, Math.Max(open, close) + below, body));
            open = close;
        }
        return result;
    }

    /// <summary>The seed a line starting at <paramref name="start"/> gets: the same start, the same candles.</summary>
    public static uint SeedOf((double X, double Y) start) =>
        (uint)((int)Math.Round(start.X) * 73856093 ^ (int)Math.Round(start.Y) * 19349663) | 1;

    /// <summary>A number from 0 to 1, the next of a fixed sequence (xorshift).</summary>
    private static double Noise(ref uint s)
    {
        s ^= s << 13;
        s ^= s >> 17;
        s ^= s << 5;
        return (s & 0xFFFFFF) / (double)0x1000000;
    }
}

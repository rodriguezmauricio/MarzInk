namespace MarzInk.Core;

/// <summary>One moving average over the candle pen's candles: its length in candles, exponential or simple, on or off, and its color.</summary>
public sealed class AverageSpec
{
    public int Period { get; set; } = 9;
    public bool Exponential { get; set; } = true;
    public bool On { get; set; } = true;
    public string Color { get; set; } = "#4C8DF6";

    /// <summary>"EMA 9" or "SMA 20", for the menu and Settings.</summary>
    public string Name => $"{(Exponential ? "EMA" : "SMA")} {Period}";
}

/// <summary>
/// Moving averages over the made-up candles (his ask, 9 Dec 2026): a line through the average close of the last N
/// candles, drawn over the candles. Pure: the same candles always give the same line.
/// </summary>
public static class Averages
{
    /// <summary>Up to three averages; out of the box EMA 9 (blue) and EMA 21 (yellow) are on, SMA 50 (violet) is off.</summary>
    public const int Max = 3;

    public static List<AverageSpec> Defaults() => new()
    {
        new AverageSpec { Period = 9, Exponential = true, On = true, Color = "#4C8DF6" },
        new AverageSpec { Period = 21, Exponential = true, On = true, Color = "#E2A93B" },
        new AverageSpec { Period = 50, Exponential = false, On = false, Color = "#B07CF2" },
    };

    /// <summary>The averages in use, from the settings (see <see cref="Sanitize"/>).</summary>
    public static IReadOnlyList<AverageSpec> InUse { get; private set; } = Defaults();

    public static void Use(IEnumerable<AverageSpec>? specs) => InUse = Sanitize(specs);

    /// <summary>Safe averages: periods from 2 to 200, a valid color (else the usual one in that place), at most <see cref="Max"/>; none saved gives the defaults.</summary>
    public static List<AverageSpec> Sanitize(IEnumerable<AverageSpec>? specs)
    {
        var list = (specs ?? Defaults()).Where(s => s != null).Take(Max).ToList();
        if (list.Count == 0) list = Defaults();
        var defaults = Defaults();
        // Fixed in place, so Settings and the menu keep working on the same averages.
        for (int i = 0; i < list.Count; i++)
        {
            var s = list[i];
            s.Period = Math.Clamp(s.Period, 2, 200);
            s.Color = ScreenInk.IsHex(s.Color) ? s.Color.Trim().ToUpperInvariant() : defaults[Math.Min(i, defaults.Count - 1)].Color;
        }
        return list;
    }

    /// <summary>
    /// The average's points, one per candle at its middle (x, y of the average close). An exponential one starts at the
    /// first close; a simple one averages what there is until it has <paramref name="period"/> candles. Fewer than two
    /// candles: none.
    /// </summary>
    public static List<(double X, double Y)> Line(IReadOnlyList<Candle> candles, int period, bool exponential)
    {
        var points = new List<(double X, double Y)>();
        if (candles.Count < 2 || period < 1) return points;
        if (exponential)
        {
            double k = 2.0 / (period + 1), value = candles[0].Close;
            foreach (var c in candles)
            {
                value = c.Close * k + value * (1 - k);
                points.Add((c.X, value));
            }
            return points;
        }
        double sum = 0;
        for (int i = 0; i < candles.Count; i++)
        {
            sum += candles[i].Close;
            if (i >= period) sum -= candles[i - period].Close;
            points.Add((candles[i].X, sum / Math.Min(i + 1, period)));
        }
        return points;
    }
}

namespace MarzInk.Core;

/// <summary>One candle of a pattern, its prices as parts of the pattern's height: 0 is the top, 1 the bottom.</summary>
public readonly record struct CandleShape(double Open, double Close, double High, double Low);

/// <summary>A named candle pattern: the ones every trader knows, or one he saved from his own candle line.</summary>
public sealed record CandlePattern(string Name, CandleShape[] Candles);

/// <summary>His own pattern as saved in the settings: a name and four numbers per candle (open, close, high, low).</summary>
public sealed class SavedPattern
{
    public string Name { get; set; } = "";
    public List<double> Values { get; set; } = new();
}

/// <summary>
/// Way B of the candle pen (his ask, 7 Dec 2026): stamp a named pattern with a click, its name under it, or save a
/// candle line he drew as a pattern of his own. Pure: shapes, placing, saving.
/// </summary>
public static class CandlePatterns
{
    private static CandleShape C(double open, double close, double high, double low) => new(open, close, high, low);

    /// <summary>The patterns that come with it, each with a few candles of lead-in so it reads in context.</summary>
    public static readonly CandlePattern[] BuiltIn =
    {
        new("Hammer", new[] { C(0.05, 0.3, 0.0, 0.34), C(0.3, 0.55, 0.27, 0.6), C(0.55, 0.5, 0.47, 1.0) }),
        new("Shooting star", new[] { C(0.95, 0.7, 0.66, 1.0), C(0.7, 0.45, 0.4, 0.73), C(0.38, 0.45, 0.0, 0.48) }),
        new("Doji", new[] { C(0.1, 0.4, 0.05, 0.45), C(0.4, 0.62, 0.35, 0.68), C(0.62, 0.63, 0.4, 0.95) }),
        new("Bullish engulfing", new[] { C(0.1, 0.35, 0.05, 0.4), C(0.35, 0.6, 0.3, 0.65), C(0.6, 0.75, 0.55, 0.8), C(0.75, 0.2, 0.12, 0.8) }),
        new("Bearish engulfing", new[] { C(0.9, 0.65, 0.6, 0.95), C(0.65, 0.4, 0.35, 0.7), C(0.4, 0.25, 0.2, 0.45), C(0.25, 0.8, 0.2, 0.88) }),
        new("Morning star", new[] { C(0.05, 0.55, 0.0, 0.6), C(0.55, 0.62, 0.5, 0.72), C(0.62, 0.12, 0.08, 0.66) }),
        new("Evening star", new[] { C(0.95, 0.45, 0.4, 1.0), C(0.45, 0.38, 0.32, 0.5), C(0.38, 0.88, 0.34, 0.92) }),
        new("Three soldiers", new[] { C(0.95, 0.7, 0.66, 1.0), C(0.7, 0.45, 0.4, 0.76), C(0.45, 0.2, 0.14, 0.52) }),
    };

    /// <summary>A pattern's height out of the box, and the least a drag can make it.</summary>
    public const double DefaultHeight = 140, MinHeight = 40;

    /// <summary>
    /// The pattern's candles on screen: centred on <paramref name="x"/>, its top at <paramref name="top"/>,
    /// <paramref name="height"/> tall, spaced like the candle line at line width <paramref name="lineWidth"/>.
    /// </summary>
    public static List<Candle> Place(CandlePattern pattern, double x, double top, double height, double lineWidth)
    {
        double step = Candles.Spacing(lineWidth), body = Candles.BodyWidth(lineWidth);
        double left = x - step * (pattern.Candles.Length - 1) / 2;
        // No gaps (his rule): each candle opens where the one before closed, as on a day-trade chart.
        return pattern.Candles.Select((c, i) => i == 0 ? c : c with { Open = pattern.Candles[i - 1].Close, High = Math.Min(c.High, pattern.Candles[i - 1].Close) }).Select((c, i) =>
        {
            double open = top + c.Open * height, close = top + c.Close * height;
            if (Math.Abs(close - open) < 1.5) close = open + 1.5; // a doji still shows a thin body
            return new Candle(left + i * step, open, close, top + Math.Min(c.High, Math.Min(c.Open, c.Close)) * height,
                top + Math.Max(c.Low, Math.Max(c.Open, c.Close)) * height, body);
        }).ToList();
    }

    /// <summary>His candles as a pattern: squeezed between their highest wick (0) and lowest (1). Null when there are none.</summary>
    public static CandlePattern? From(string name, IReadOnlyList<Candle> candles, int most = 12)
    {
        if (candles.Count == 0) return null;
        var last = candles.Skip(Math.Max(0, candles.Count - most)).ToList(); // a long line keeps its end, where the idea is
        double top = last.Min(c => c.High), bottom = last.Max(c => c.Low), h = Math.Max(1, bottom - top);
        double P(double y) => Math.Clamp((y - top) / h, 0, 1);
        return new CandlePattern(name.Trim(), last.Select(c => new CandleShape(P(c.Open), P(c.Close), P(c.High), P(c.Low))).ToArray());
    }

    /// <summary>A pattern as saved: its name and four numbers a candle.</summary>
    public static SavedPattern Save(CandlePattern p) => new()
    {
        Name = p.Name,
        Values = p.Candles.SelectMany(c => new[] { Math.Round(c.Open, 4), Math.Round(c.Close, 4), Math.Round(c.High, 4), Math.Round(c.Low, 4) }).ToList(),
    };

    /// <summary>A saved pattern read back, or null when it is broken (no name, no candles, numbers out of 0 to 1).</summary>
    public static CandlePattern? Load(SavedPattern? s)
    {
        if (s == null || string.IsNullOrWhiteSpace(s.Name) || s.Values == null || s.Values.Count < 4 || s.Values.Count % 4 != 0) return null;
        if (s.Values.Any(v => double.IsNaN(v) || v < 0 || v > 1)) return null;
        var shapes = new CandleShape[s.Values.Count / 4];
        for (int i = 0; i < shapes.Length; i++) shapes[i] = new(s.Values[i * 4], s.Values[i * 4 + 1], s.Values[i * 4 + 2], s.Values[i * 4 + 3]);
        return new CandlePattern(s.Name.Trim(), shapes);
    }

    /// <summary>A name not taken yet: "My pattern 1", "My pattern 2"...</summary>
    public static string NextName(IEnumerable<string> taken)
    {
        var used = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        for (int n = 1; ; n++) if (!used.Contains($"My pattern {n}")) return $"My pattern {n}";
    }

    /// <summary>The pattern called <paramref name="name"/>: his own first (he may have saved over a known name), then the built-in ones.</summary>
    public static CandlePattern? Find(string? name, IEnumerable<SavedPattern>? saved) =>
        string.IsNullOrWhiteSpace(name) ? null
        : (saved ?? Enumerable.Empty<SavedPattern>()).Select(Load).FirstOrDefault(p => p != null && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
          ?? BuiltIn.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
}

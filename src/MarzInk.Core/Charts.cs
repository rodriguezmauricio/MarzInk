namespace MarzInk.Core;

/// <summary>How a candle chart is drawn. The same made-up prices, four ways to show them (his ask, 9 Dec 2026: switch the chart type in class).</summary>
public enum ChartKind
{
    /// <summary>Candlesticks: a body from open to close and a wick (the usual look).</summary>
    Candles,
    /// <summary>OHLC bars: a line from high to low, a tick left at the open and a tick right at the close.</summary>
    Bars,
    /// <summary>One line through the closes.</summary>
    Line,
    /// <summary>The close line with the space under it filled.</summary>
    Area,
}

/// <summary>
/// The candle chart's own options (right-click on a chart, 9 Dec 2026): its type, where it sits, and the line it was
/// drawn from, which stays adjustable with a few dots. Pure: the same input always gives the same answer.
/// </summary>
public static class Charts
{
    /// <summary>The kinds in menu order.</summary>
    public static readonly ChartKind[] All = { ChartKind.Candles, ChartKind.Bars, ChartKind.Line, ChartKind.Area };

    /// <summary>A saved name back to a kind; missing or unknown is candles, as charts were before.</summary>
    public static ChartKind Parse(string? name) =>
        Enum.TryParse<ChartKind>(name, ignoreCase: true, out var kind) && Enum.IsDefined(kind) ? kind : ChartKind.Candles;

    /// <summary>
    /// The box a chart covers (wicks and bodies), grown by <paramref name="pad"/> on every side, so a right-click near
    /// it still finds it. No candles: null.
    /// </summary>
    public static (double Left, double Top, double Right, double Bottom)? Bounds(IReadOnlyList<Candle> candles, double pad)
    {
        if (candles.Count == 0) return null;
        double left = candles.Min(c => c.X - c.Width / 2), right = candles.Max(c => c.X + c.Width / 2);
        double top = candles.Min(c => c.High), bottom = candles.Max(c => c.Low);
        return (left - pad, top - pad, right + pad, bottom + pad);
    }

    public static bool Contains((double Left, double Top, double Right, double Bottom)? box, double x, double y) =>
        box is { } b && x >= b.Left && x <= b.Right && y >= b.Top && y <= b.Bottom;

    /// <summary>The line and area kinds: the first open, then each close, at the candles' middles.</summary>
    public static List<(double X, double Y)> ClosePoints(IReadOnlyList<Candle> candles)
    {
        var points = new List<(double X, double Y)>();
        if (candles.Count == 0) return points;
        points.Add((candles[0].X - candles[0].Width, candles[0].Open));
        foreach (var c in candles) points.Add((c.X, c.Close));
        return points;
    }

    /// <summary>Where an area's fill stops: a little under the lowest wick.</summary>
    public static double AreaFloor(IReadOnlyList<Candle> candles) => candles.Count == 0 ? 0 : candles.Max(c => c.Low) + 6;

    /// <summary>
    /// The adjust dots of a drawn line: its first and last point and some between, about one each
    /// <paramref name="every"/> units along it, 3 to 9 in all. Indexes into <paramref name="path"/>, in order, no repeats.
    /// </summary>
    public static List<int> Handles(IReadOnlyList<(double X, double Y)> path, double every = 140)
    {
        var result = new List<int>();
        if (path.Count == 0) return result;
        if (path.Count == 1) return new() { 0 };
        var along = Along(path);
        double total = along[^1];
        int count = Math.Clamp((int)Math.Round(total / Math.Max(1, every)) + 1, 3, 9);
        for (int k = 0; k < count; k++)
        {
            double target = total * k / (count - 1);
            int best = 0;
            for (int i = 1; i < along.Length; i++)
                if (Math.Abs(along[i] - target) < Math.Abs(along[best] - target)) best = i;
            if (!result.Contains(best)) result.Add(best);
        }
        result.Sort();
        return result;
    }

    /// <summary>
    /// The line with the dot at <paramref name="handle"/> (a path index from <see cref="Handles"/>) moved by
    /// (<paramref name="dx"/>, <paramref name="dy"/>): that point moves all the way, and the line around it follows
    /// smoothly, less and less, until the next dot on each side, which stay put. So one dot reshapes one stretch.
    /// </summary>
    public static List<(double X, double Y)> DragHandle(IReadOnlyList<(double X, double Y)> path, IReadOnlyList<int> handles, int handle, double dx, double dy)
    {
        var result = path.ToList();
        int at = handles.ToList().IndexOf(handle);
        if (at < 0 || handle < 0 || handle >= path.Count) return result;
        var along = Along(path);
        int before = at > 0 ? handles[at - 1] : -1, after = at < handles.Count - 1 ? handles[at + 1] : -1;
        for (int i = 0; i < path.Count; i++)
        {
            double weight;
            if (i == handle) weight = 1;
            else if (i < handle)
                weight = before < 0 ? 1 : i <= before ? 0 : Ease((along[i] - along[before]) / Math.Max(1e-9, along[handle] - along[before]));
            else
                weight = after < 0 ? 1 : i >= after ? 0 : Ease((along[after] - along[i]) / Math.Max(1e-9, along[after] - along[handle]));
            if (weight > 0) result[i] = (path[i].X + dx * weight, path[i].Y + dy * weight);
        }
        return result;
    }

    /// <summary>0 to 1 eased in and out, so the bend has no corner where it starts.</summary>
    private static double Ease(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>The distance along the line to each point.</summary>
    private static double[] Along(IReadOnlyList<(double X, double Y)> path)
    {
        var along = new double[path.Count];
        for (int i = 1; i < path.Count; i++)
        {
            double ddx = path[i].X - path[i - 1].X, ddy = path[i].Y - path[i - 1].Y;
            along[i] = along[i - 1] + Math.Sqrt(ddx * ddx + ddy * ddy);
        }
        return along;
    }
}

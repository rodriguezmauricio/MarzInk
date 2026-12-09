using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// A line drawn with the candle pen: an ordinary ink stroke holding the dragged points, drawn as the candlesticks
/// <see cref="Candles.Along"/> makes of them. Being a stroke, it undoes, clears, shows during Use apps and lands in a
/// copy like the pen's ink. Never split into pieces: each candle opens where the last one closed.
/// </summary>
internal sealed class CandleStroke : Stroke
{
    private static readonly Dictionary<string, Brush> brushes = new();

    private static Brush BrushOf(string hex)
    {
        if (!brushes.TryGetValue(hex, out var brush)) brushes[hex] = brush = Frozen(hex);
        return brush;
    }

    public CandleStroke(StylusPointCollection points, DrawingAttributes attributes) : base(points, attributes)
    {
    }

    private static Brush Frozen(string hex)
    {
        var (r, g, b) = InkText.Parse(hex);
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public List<(double X, double Y)> Path => StylusPoints.Select(p => (p.X, p.Y)).ToList();

    protected override void DrawCore(DrawingContext dc, DrawingAttributes attributes)
    {
        var candles = Candles.Along(Path, attributes.Width);
        Paint(dc, candles, attributes.Width);
        PaintAverages(dc, candles, attributes.Width);
    }

    /// <summary>The moving averages that are on, as smooth lines over the candles (see <see cref="Averages"/>).</summary>
    internal static void PaintAverages(DrawingContext dc, IReadOnlyList<Candle> candles, double width)
    {
        if (candles.Count < 2) return;
        double thickness = Math.Clamp(width * 0.45, 1.5, 3.5);
        foreach (var spec in Averages.InUse.Where(a => a.On))
        {
            var points = Averages.Line(candles, spec.Period, spec.Exponential);
            if (points.Count < 2) continue;
            var line = new Pen(BrushOf(spec.Color), thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(null, line, PathArrowLike(points));
        }
    }

    /// <summary>A soft curve through the points: each corner becomes a curve between the middles of its two sides.</summary>
    private static Geometry PathArrowLike(List<(double X, double Y)> p)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(p[0].X, p[0].Y), false, false);
            for (int i = 1; i < p.Count - 1; i++)
                c.QuadraticBezierTo(new Point(p[i].X, p[i].Y), new Point((p[i].X + p[i + 1].X) / 2, (p[i].Y + p[i + 1].Y) / 2), true, true);
            c.LineTo(new Point(p[^1].X, p[^1].Y), true, true);
        }
        g.Freeze();
        return g;
    }

    /// <summary>Draws candles: a wick and a body each, green up and red down (or his own colors).</summary>
    internal static void Paint(DrawingContext dc, IEnumerable<Candle> candles, double width)
    {
        double wick = Math.Clamp(width * 0.35, 1.2, 3);
        foreach (var c in candles)
        {
            var brush = BrushOf(c.Up ? Candles.UpColor : Candles.DownColor);
            dc.DrawLine(new Pen(brush, wick), new Point(c.X, c.High), new Point(c.X, c.Low));
            double top = Math.Min(c.Open, c.Close), height = Math.Max(1.5, Math.Abs(c.Close - c.Open));
            dc.DrawRectangle(brush, null, new Rect(c.X - c.Width / 2, top, c.Width, height));
        }
    }
}

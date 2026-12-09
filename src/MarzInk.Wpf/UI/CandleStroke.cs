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

    public CandleStroke(StylusPointCollection points, DrawingAttributes attributes, ChartKind kind = ChartKind.Candles, uint? seed = null) : base(points, attributes)
    {
        Kind = kind;
        Seed = seed ?? (points.Count > 0 ? Candles.SeedOf((points[0].X, points[0].Y)) : 1u);
    }

    /// <summary>How this chart is drawn (right-click > Chart type). Each chart keeps its own.</summary>
    public ChartKind Kind { get; private set; }

    /// <summary>Fixed when drawn, so adjusting the line later bends the same candles instead of making new ones.</summary>
    public uint Seed { get; }

    /// <summary>The candles as drawn now.</summary>
    public List<Candle> Chart => Candles.Along(Path, DrawingAttributes.Width, Seed);

    /// <summary>Switches the chart type and draws it again.</summary>
    public void SetKind(ChartKind kind)
    {
        Kind = kind;
        DrawingAttributes = DrawingAttributes.Clone();
    }

    /// <summary>The adjusted line: the chart follows it.</summary>
    public void SetPath(IReadOnlyList<(double X, double Y)> path) =>
        StylusPoints = new StylusPointCollection(path.Select(p => new StylusPoint(p.X, p.Y)));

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
        var candles = Candles.Along(Path, attributes.Width, Seed);
        Paint(dc, candles, attributes.Width, Kind);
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

    /// <summary>Draws the chart as <paramref name="kind"/>: candles, OHLC bars, a close line or a filled area.</summary>
    internal static void Paint(DrawingContext dc, IReadOnlyList<Candle> candles, double width, ChartKind kind)
    {
        if (candles.Count == 0) return;
        switch (kind)
        {
            case ChartKind.Bars:
                double stick = Math.Clamp(width * 0.4, 1.4, 3.2);
                foreach (var c in candles)
                {
                    var pen = new Pen(BrushOf(c.Up ? Candles.UpColor : Candles.DownColor), stick) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
                    double tick = c.Width / 2;
                    dc.DrawLine(pen, new Point(c.X, c.High), new Point(c.X, c.Low));
                    dc.DrawLine(pen, new Point(c.X - tick, c.Open), new Point(c.X, c.Open));
                    dc.DrawLine(pen, new Point(c.X, c.Close), new Point(c.X + tick, c.Close));
                }
                return;
            case ChartKind.Line:
            case ChartKind.Area:
                var points = Charts.ClosePoints(candles);
                bool up = candles[^1].Close <= candles[0].Open;
                var color = BrushOf(up ? Candles.UpColor : Candles.DownColor);
                var line = new Pen(color, Math.Clamp(width * 0.55, 2, 4)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                if (kind == ChartKind.Area)
                {
                    double floor = Charts.AreaFloor(candles);
                    var fill = new StreamGeometry();
                    using (var g = fill.Open())
                    {
                        g.BeginFigure(new Point(points[0].X, floor), true, true);
                        foreach (var p in points) g.LineTo(new Point(p.X, p.Y), false, true);
                        g.LineTo(new Point(points[^1].X, floor), false, true);
                    }
                    fill.Freeze();
                    var (r, gr, b) = InkText.Parse(up ? Candles.UpColor : Candles.DownColor);
                    double top = candles.Min(c => c.High);
                    var shade = new LinearGradientBrush(Color.FromArgb(0x66, r, gr, b), Color.FromArgb(0x08, r, gr, b), new Point(0, 0), new Point(0, 1))
                    { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, top), EndPoint = new Point(0, floor) };
                    shade.Freeze();
                    dc.DrawGeometry(shade, null, fill);
                }
                var path = new StreamGeometry();
                using (var g = path.Open())
                {
                    g.BeginFigure(new Point(points[0].X, points[0].Y), false, false);
                    foreach (var p in points.Skip(1)) g.LineTo(new Point(p.X, p.Y), true, true);
                }
                path.Freeze();
                dc.DrawGeometry(null, line, path);
                return;
        }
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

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

    protected override void DrawCore(DrawingContext dc, DrawingAttributes attributes) => Paint(dc, Candles.Along(Path, attributes.Width), attributes.Width);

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

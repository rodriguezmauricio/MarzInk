using System.Globalization;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// A stamped candle pattern: an ink stroke of two points (the pattern's top centre and its bottom), drawn as the
/// pattern's candles with its name on a yellow tag under them. Being a stroke, it undoes, clears and lands in a copy
/// like the rest of the ink.
/// </summary>
internal sealed class PatternStroke : Stroke
{
    private static readonly Typeface Face = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    public PatternStroke(CandlePattern pattern, Point top, double height, DrawingAttributes attributes, ChartKind kind = ChartKind.Candles)
        : base(new StylusPointCollection(new[] { new StylusPoint(top.X, top.Y), new StylusPoint(top.X, top.Y + height) }), attributes)
    {
        Pattern = pattern;
        Kind = kind;
    }

    /// <summary>How this pattern is drawn (right-click > Chart type).</summary>
    public ChartKind Kind { get; private set; }

    public void SetKind(ChartKind kind)
    {
        Kind = kind;
        DrawingAttributes = DrawingAttributes.Clone();
    }

    /// <summary>The candles as drawn now.</summary>
    public List<Candle> Chart => CandlePatterns.Place(Pattern, X, Top, Height, DrawingAttributes.Width);

    public CandlePattern Pattern { get; }

    /// <summary>For the tag's letters; the window sets it from its screen.</summary>
    public static double PixelsPerDip { get; set; } = 1;

    public double X => StylusPoints[0].X;
    public double Top => StylusPoints[0].Y;
    public double Height => Math.Max(CandlePatterns.MinHeight, StylusPoints[1].Y - StylusPoints[0].Y);

    /// <summary>The pointer dragged down to <paramref name="y"/>: the pattern grows to there.</summary>
    public void StretchTo(double y) => StylusPoints[1] = new StylusPoint(X, Math.Max(Top + CandlePatterns.MinHeight, y));

    protected override void DrawCore(DrawingContext dc, DrawingAttributes attributes)
    {
        var candles = CandlePatterns.Place(Pattern, X, Top, Height, attributes.Width);
        CandleStroke.Paint(dc, candles, attributes.Width, Kind);
        // The name on a yellow tag with black letters, as every tool's usual look (his ask).
        var text = new FormattedText(Pattern.Name, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Face, 13, Brushes.Black, PixelsPerDip);
        double w = text.Width + 16, h = text.Height + 6, y = candles.Max(c => c.Low) + 8;
        var yellow = new SolidColorBrush((Color)ColorConverter.ConvertFromString(InkText.Tones[InkSettings.YellowTone]));
        yellow.Freeze();
        dc.DrawRoundedRectangle(yellow, null, new Rect(X - w / 2, y, w, h), 5, 5);
        dc.DrawText(text, new Point(X - text.Width / 2, y + 3));
    }
}

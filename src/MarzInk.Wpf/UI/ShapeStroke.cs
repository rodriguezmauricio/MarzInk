using System.Globalization;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// A circle, a straight line or a numbered step in Draw on screen: an ordinary ink stroke of two points that draws
/// itself as the shape. Being a stroke, it undoes, redoes, clears and lands in a copy like the pen's ink. For a circle
/// the points are its box's corners, for a line its ends, for a step its centre (twice) and <see cref="Number"/>.
/// </summary>
internal sealed class ShapeStroke : Stroke
{
    public ShapeStroke(ShapeKind kind, Point start, DrawingAttributes attributes, int number = 0)
        : base(new StylusPointCollection(new[] { new StylusPoint(start.X, start.Y), new StylusPoint(start.X, start.Y) }), attributes)
    {
        Kind = kind;
        Number = number;
    }

    /// <summary>Screen scale, for the step's number to be drawn sharp.</summary>
    public static double PixelsPerDip { get; set; } = 1;

    public ShapeKind Kind { get; }
    public int Number { get; }

    public BalloonPoint From => new(StylusPoints[0].X, StylusPoints[0].Y);
    public BalloonPoint To => new(StylusPoints[1].X, StylusPoints[1].Y);

    /// <summary>The far corner or end moves to <paramref name="end"/>.</summary>
    public void SetEnd(BalloonPoint end) => StylusPoints[1] = new StylusPoint(end.X, end.Y);

    /// <summary>Both points move (a step being dragged into place, or a shape put back from a copy).</summary>
    public void SetEnds(BalloonPoint from, BalloonPoint to)
    {
        StylusPoints[0] = new StylusPoint(from.X, from.Y);
        StylusPoints[1] = new StylusPoint(to.X, to.Y);
    }

    /// <summary>A circle or line dragged too short to mean anything (a step is never nothing).</summary>
    public bool IsNothing => Kind != ShapeKind.Step && !Shapes.IsBigEnough(From, To);

    protected override void DrawCore(DrawingContext dc, DrawingAttributes attributes)
    {
        if (StylusPoints.Count < 2) return;
        var brush = new SolidColorBrush(attributes.Color);
        brush.Freeze();
        var line = new Pen(brush, attributes.Width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        static Point P(BalloonPoint p) => new(p.X, p.Y);
        switch (Kind)
        {
            case ShapeKind.Line:
                if (!IsNothing) dc.DrawLine(line, P(From), P(To));
                break;
            case ShapeKind.Circle:
                if (IsNothing) break;
                var (x, y, w, h) = Shapes.Box(From, To);
                dc.DrawEllipse(null, line, new Point(x + w / 2, y + h / 2), w / 2, h / 2);
                break;
            case ShapeKind.Step:
                double d = Shapes.StepDiameter(attributes.Width);
                var centre = P(From);
                dc.DrawEllipse(brush, null, centre, d / 2, d / 2);
                // The number in black on light colors (yellow, his usual) and in cream on dark ones.
                var hex = $"#{attributes.Color.R:X2}{attributes.Color.G:X2}{attributes.Color.B:X2}";
                var words = (Color)ColorConverter.ConvertFromString(InkText.OnColor(hex));
                var ink = new SolidColorBrush(words);
                ink.Freeze();
                var text = new FormattedText($"{Number}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(InkFonts.Menu, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), d * (Number >= 10 ? 0.46 : 0.56), ink, PixelsPerDip);
                dc.DrawText(text, new Point(centre.X - text.Width / 2, centre.Y - text.Height / 2));
                break;
        }
    }
}

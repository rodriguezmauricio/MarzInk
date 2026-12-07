using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// An arrow in Draw on screen: an ordinary ink stroke of two points (where it starts and where the head points) that
/// draws itself as a line with a filled head. Being a stroke, it undoes, clears, shows during Use apps and lands in a
/// copy exactly like the pen's ink does.
/// </summary>
internal sealed class ArrowStroke : Stroke
{
    public ArrowStroke(Point start, DrawingAttributes attributes)
        : base(new StylusPointCollection(new[] { new StylusPoint(start.X, start.Y), new StylusPoint(start.X, start.Y) }), attributes)
    {
    }

    public BalloonPoint From => new(StylusPoints[0].X, StylusPoints[0].Y);
    public BalloonPoint To => new(StylusPoints[1].X, StylusPoints[1].Y);

    /// <summary>The head's tip moves to <paramref name="end"/>.</summary>
    public void PointTo(BalloonPoint end) => StylusPoints[1] = new StylusPoint(end.X, end.Y);

    /// <summary>Both ends move (an arrow being edited).</summary>
    public void SetEnds(BalloonPoint from, BalloonPoint to)
    {
        StylusPoints[0] = new StylusPoint(from.X, from.Y);
        StylusPoints[1] = new StylusPoint(to.X, to.Y);
    }

    /// <summary>A drag shorter than a few units is no arrow.</summary>
    public bool IsNothing => !Arrows.IsBigEnough(From, To);

    protected override void DrawCore(DrawingContext dc, DrawingAttributes attributes)
    {
        if (StylusPoints.Count < 2 || Arrows.Shape(From, To, attributes.Width) is not { } shape) return;
        var brush = new SolidColorBrush(attributes.Color);
        brush.Freeze();
        static Point P(BalloonPoint p) => new(p.X, p.Y);
        var line = new Pen(brush, attributes.Width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawLine(line, P(shape.Start), P(shape.ShaftEnd));
        var head = new StreamGeometry();
        using (var c = head.Open())
        {
            c.BeginFigure(P(shape.Tip), isFilled: true, isClosed: true);
            c.LineTo(P(shape.Left), true, false);
            c.LineTo(P(shape.Right), true, false);
        }
        head.Freeze();
        // A thin round-cornered edge on the head, so its three points are not sharp spikes.
        dc.DrawGeometry(brush, new Pen(brush, attributes.Width * 0.5) { LineJoin = PenLineJoin.Round }, head);
    }
}

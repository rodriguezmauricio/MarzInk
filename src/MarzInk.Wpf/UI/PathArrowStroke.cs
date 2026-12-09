using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// A path arrow in Draw on screen: the line you drew, smoothed, with a filled head pointing the way it ends. An
/// ordinary ink stroke of the drawn points, so it undoes, clears and lands in a copy like the pen's ink.
/// </summary>
internal sealed class PathArrowStroke : Stroke
{
    public PathArrowStroke(Point start, DrawingAttributes attributes)
        : base(new StylusPointCollection(new[] { new StylusPoint(start.X, start.Y) }), attributes)
    {
    }

    public PathArrowStroke(IReadOnlyList<BalloonPoint> path, DrawingAttributes attributes)
        : base(new StylusPointCollection(path.Select(p => new StylusPoint(p.X, p.Y))), attributes)
    {
    }

    public List<BalloonPoint> Path => StylusPoints.Select(p => new BalloonPoint(p.X, p.Y)).ToList();

    /// <summary>Too short along the line to be meant.</summary>
    public bool IsNothing => Paths.Length(Path) < Paths.MinLength;

    /// <summary>The drawn line with the points that add nothing taken out (once the button is up).</summary>
    public void Simplify()
    {
        var simple = Paths.Simplify(Path, 1.0);
        if (simple.Count == StylusPoints.Count) return;
        StylusPoints = new StylusPointCollection(simple.Select(p => new StylusPoint(p.X, p.Y)));
    }

    protected override void DrawCore(DrawingContext dc, DrawingAttributes attributes)
    {
        if (Paths.Arrow(Path, attributes.Width) is not { } arrow) return;
        var brush = new SolidColorBrush(attributes.Color);
        brush.Freeze();
        static Point P(BalloonPoint p) => new(p.X, p.Y);
        var line = new Pen(brush, attributes.Width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        dc.DrawGeometry(null, line, Smooth(arrow.Shaft));
        var head = new StreamGeometry();
        using (var c = head.Open())
        {
            c.BeginFigure(P(arrow.Head.Tip), isFilled: true, isClosed: true);
            c.LineTo(P(arrow.Head.Left), true, false);
            c.LineTo(P(arrow.Head.Right), true, false);
        }
        head.Freeze();
        dc.DrawGeometry(brush, new Pen(brush, attributes.Width * 0.5) { LineJoin = PenLineJoin.Round }, head);
    }

    /// <summary>A soft curve through the points: each corner becomes a curve between the middles of its two sides.</summary>
    internal static Geometry Smooth(IReadOnlyList<BalloonPoint> points, bool closed = false)
    {
        static Point P(BalloonPoint p) => new(p.X, p.Y);
        static Point Mid(BalloonPoint a, BalloonPoint b) => new((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(P(points[0]), isFilled: closed, isClosed: closed);
            for (int i = 1; i < points.Count - 1; i++) c.QuadraticBezierTo(P(points[i]), Mid(points[i], points[i + 1]), true, true);
            if (points.Count > 1) c.LineTo(P(points[^1]), true, true);
        }
        g.Freeze();
        return g;
    }
}

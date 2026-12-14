using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// A link between two drawings (a frame, balloon, sticky note, text or step): a dashed curve with an arrow head that
/// follows both ends (see <see cref="Links"/>). It is a stroke, so Undo, Delete, the eraser, copies and the Use apps
/// view treat it like any other. Its two points are kept at its ends so its box is right for hits; what it draws is
/// worked out from the ends' boxes at draw time. When an end is gone (deleted, undone), it draws nothing until it
/// comes back.
/// </summary>
internal sealed class LinkStroke : Stroke
{
    private readonly Func<object, BalloonRect?> boxOf;

    public LinkStroke(object from, object to, Func<object, BalloonRect?> boxOf, DrawingAttributes attributes)
        : base(new StylusPointCollection(new[] { new StylusPoint(0, 0), new StylusPoint(0, 0) }), attributes)
    {
        From = from;
        To = to;
        this.boxOf = boxOf;
        Follow();
    }

    /// <summary>The ends: an <see cref="InkNote"/> or a step <see cref="ShapeStroke"/>.</summary>
    public object From { get; }
    public object To { get; }

    private (BalloonPoint Start, BalloonPoint End)? Ends() =>
        boxOf(From) is { } a && boxOf(To) is { } b ? Links.Ends(a, b) : null;

    /// <summary>An end moved, went or came back: the link follows (and redraws).</summary>
    public void Follow()
    {
        if (Ends() is not { } ends)
        {
            OnInvalidated(EventArgs.Empty); // an end went: draw nothing now
            return;
        }
        var (s, e) = ends;
        if (StylusPoints[0].X == s.X && StylusPoints[0].Y == s.Y && StylusPoints[1].X == e.X && StylusPoints[1].Y == e.Y)
        {
            OnInvalidated(EventArgs.Empty); // an end came back or went: draw again
            return;
        }
        StylusPoints[0] = new StylusPoint(s.X, s.Y);
        StylusPoints[1] = new StylusPoint(e.X, e.Y);
    }

    protected override void DrawCore(DrawingContext dc, DrawingAttributes attributes)
    {
        if (Ends() is not { } ends) return;
        var (s, e) = ends;
        var (c1, c2) = Links.Curve(s, e);
        static Point P(BalloonPoint p) => new(p.X, p.Y);
        var figure = new PathFigure { StartPoint = P(s) };
        figure.Segments.Add(new BezierSegment(P(c1), P(c2), P(e), true));
        var curve = new PathGeometry(new[] { figure });
        curve.Freeze();
        var brush = new SolidColorBrush(attributes.Color);
        brush.Freeze();
        double w = attributes.Width;
        var halo = new Pen(new SolidColorBrush(Color.FromArgb(0x73, 0, 0, 0)), w + 3) { DashStyle = new DashStyle(new[] { 2.6, 1.8 }, 0), DashCap = PenLineCap.Round };
        var line = new Pen(brush, w) { DashStyle = new DashStyle(new[] { 2.6, 1.8 }, 0), DashCap = PenLineCap.Round };
        dc.DrawGeometry(null, halo, curve);
        dc.DrawGeometry(null, line, curve);
        // The head points along the curve's last stretch (from the second control point to the end).
        var dir = new Vector(e.X - c2.X, e.Y - c2.Y);
        if (dir.Length < 1e-6) dir = new Vector(e.X - s.X, e.Y - s.Y);
        if (dir.Length < 1e-6) return;
        dir.Normalize();
        var side = new Vector(-dir.Y, dir.X);
        double len = 7 + w * 2.2, half = 4 + w * 1.3;
        var tip = P(e);
        var head = new StreamGeometry();
        using (var g = head.Open())
        {
            g.BeginFigure(tip, true, true);
            g.LineTo(tip - dir * len + side * half, true, false);
            g.LineTo(tip - dir * len - side * half, true, false);
        }
        head.Freeze();
        dc.DrawGeometry(brush, new Pen(new SolidColorBrush(Color.FromArgb(0x73, 0, 0, 0)), 1.5), head);
    }
}

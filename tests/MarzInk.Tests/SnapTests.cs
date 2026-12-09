using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class SnapTests
{
    private static BalloonPoint P(double x, double y) => new(x, y);

    private static List<BalloonPoint> Wobbly(BalloonPoint a, BalloonPoint b, int n = 40, double wobble = 2) =>
        Enumerable.Range(0, n + 1).Select(i => P(a.X + (b.X - a.X) * i / n, a.Y + (b.Y - a.Y) * i / n + wobble * Math.Sin(i))).ToList();

    [Fact]
    public void A_rough_straight_stroke_becomes_a_line()
    {
        var r = Snap.Recognize(Wobbly(P(100, 100), P(400, 160)));
        Assert.Equal(SnapKind.Line, r.Kind);
        Assert.Equal(P(100, 100), r.A);
    }

    [Fact]
    public void A_rough_loop_becomes_a_circle_in_its_box()
    {
        var loop = Enumerable.Range(0, 61).Select(i =>
        {
            double t = i / 60.0 * 2 * Math.PI * 0.97, r = 1 + 0.06 * Math.Sin(5 * t);
            return P(300 + 120 * r * Math.Cos(t), 200 + 70 * r * Math.Sin(t));
        }).ToList();
        var result = Snap.Recognize(loop);
        Assert.Equal(SnapKind.Circle, result.Kind);
        Assert.InRange(result.B.X - result.A.X, 230, 260);
        Assert.InRange(result.B.Y - result.A.Y, 130, 155);
    }

    [Fact]
    public void A_line_with_a_flick_back_becomes_an_arrow()
    {
        var s = Wobbly(P(100, 300), P(400, 300), wobble: 1.5);
        s.AddRange(Wobbly(P(400, 300), P(375, 280), 6, 0).Skip(1));
        var r = Snap.Recognize(s);
        Assert.Equal(SnapKind.Arrow, r.Kind);
        Assert.Equal(400, r.B.X, 0);
        Assert.Equal(P(100, 300), r.A);
    }

    [Fact]
    public void Scribbles_and_tiny_strokes_stay_as_drawn()
    {
        var scribble = Enumerable.Range(0, 80).Select(i => P(100 + i * 4, 100 + (i % 2 == 0 ? 0 : 40))).ToList();
        Assert.Equal(SnapKind.None, Snap.Recognize(scribble).Kind);
        Assert.Equal(SnapKind.None, Snap.Recognize(new[] { P(0, 0), P(5, 5), P(10, 9) }).Kind);
        // A wave is not a line, nor a circle.
        var wave = Enumerable.Range(0, 60).Select(i => P(i * 6, 100 + 40 * Math.Sin(i / 6.0))).ToList();
        Assert.Equal(SnapKind.None, Snap.Recognize(wave).Kind);
        // A "U" comes back toward the start but is no circle.
        var u = new List<BalloonPoint>();
        u.AddRange(Wobbly(P(100, 100), P(100, 300), 20, 0));
        u.AddRange(Wobbly(P(100, 300), P(160, 300), 6, 0).Skip(1));
        u.AddRange(Wobbly(P(160, 300), P(160, 110), 20, 0).Skip(1));
        Assert.NotEqual(SnapKind.Circle, Snap.Recognize(u).Kind);
    }
}

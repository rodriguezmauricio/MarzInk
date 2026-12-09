using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class PathTests
{
    private static BalloonPoint P(double x, double y) => new(x, y);

    private static List<BalloonPoint> Wave() =>
        Enumerable.Range(0, 101).Select(i => P(i * 4, 50 + 30 * Math.Sin(i / 10.0))).ToList();

    [Fact]
    public void Simplify_keeps_the_ends_and_the_shape()
    {
        var straight = Enumerable.Range(0, 50).Select(i => P(i * 2, i * 2)).ToList();
        Assert.Equal(new[] { P(0, 0), P(98, 98) }, Paths.Simplify(straight));
        var wave = Wave();
        var simple = Paths.Simplify(wave);
        Assert.True(simple.Count < wave.Count / 2, $"{simple.Count} points");
        Assert.Equal(wave[0], simple[0]);
        Assert.Equal(wave[^1], simple[^1]);
        foreach (var p in wave)
            Assert.True(Enumerable.Range(1, simple.Count - 1).Min(i => Arrows.DistanceToLine(simple[i - 1], simple[i], p)) <= 1.5001);
    }

    [Fact]
    public void Back_from_the_end_walks_along_the_line()
    {
        var l = new List<BalloonPoint> { P(0, 0), P(100, 0), P(100, 50) };
        Assert.Equal(150, Paths.Length(l));
        Assert.Equal(P(100, 30), Paths.BackFromEnd(l, 20));
        Assert.Equal(P(80, 0), Paths.BackFromEnd(l, 70));
        Assert.Equal(P(0, 0), Paths.BackFromEnd(l, 999));
        var trimmed = Paths.TrimEnd(l, 70);
        Assert.Equal(new[] { P(0, 0), P(80, 0) }, trimmed);
    }

    [Fact]
    public void A_path_arrow_points_the_way_the_line_ends()
    {
        // Drawn right, then down: the head points down.
        var l = new List<BalloonPoint> { P(0, 0), P(200, 0), P(200, 120) };
        var (shaft, head) = Paths.Arrow(l, 3.5)!.Value;
        Assert.Equal(P(200, 120), head.Tip);
        Assert.True(head.Left.Y < 120 && head.Right.Y < 120);
        Assert.True(Math.Abs(head.Left.X - head.Right.X) > 5); // across the line going down
        Assert.True(shaft[^1].Y < 120); // the line stops inside the head
        Assert.Equal(P(0, 0), shaft[0]);
    }

    [Fact]
    public void A_tiny_path_is_no_arrow()
    {
        Assert.Null(Paths.Arrow(new[] { P(0, 0), P(5, 5) }, 3));
        Assert.Null(Paths.Arrow(new[] { P(0, 0) }, 3));
    }

    [Fact]
    public void Warp_moves_the_ends_and_keeps_the_curve()
    {
        var wave = Paths.Simplify(Wave());
        var moved = Paths.Warp(wave, P(10, 10), P(wave[^1].X + 40, wave[^1].Y));
        Assert.Equal(P(10, 10), moved[0]);
        Assert.Equal(wave[^1].X + 40, moved[^1].X, 6);
        Assert.Equal(wave.Count, moved.Count);
        // Unchanged ends: the same path.
        Assert.Equal(wave, Paths.Warp(wave, wave[0], wave[^1]));
    }

    [Fact]
    public void The_tail_stops_at_the_bubble()
    {
        var l = new List<BalloonPoint> { P(0, 0), P(100, 0), P(200, 0) };
        var cut = Paths.UntilInside(l, new BalloonRect(150, -20, 100, 40));
        Assert.Equal(P(100, 0), cut[^2]);
        Assert.Equal(150, cut[^1].X, 0);
        Assert.Equal(l, Paths.UntilInside(l, new BalloonRect(500, 500, 10, 10)));
    }

    [Fact]
    public void The_ribbon_is_thin_at_the_tip_and_wide_at_the_bubble()
    {
        var l = new List<BalloonPoint> { P(0, 0), P(50, 0), P(100, 0) };
        var r = Paths.Ribbon(l, 1.5, 11);
        Assert.Equal(6, r.Count);
        Assert.Equal(1.5, Math.Abs(r[0].Y), 6);
        Assert.Equal(11, Math.Abs(r[2].Y), 6);
        Assert.Equal(-r[2].Y, r[3].Y, 6); // back along the other side
    }

    [Fact]
    public void Path_tools_survive_a_saved_copy()
    {
        var dir = Path.Combine(Path.GetTempPath(), "marzink-paths-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new HistoryStore(dir);
            var entry = store.Create(DateTime.Now);
            var session = new SessionData { Width = 800, Height = 600 };
            session.PathArrows.Add(new PathData(new() { 0, 0, 50, 20, 100, 0 }, "#FFE2A93B", 3.5));
            session.Notes.Add(new NoteData("Balloon", 10, 10, 200, 200, "Hi", Path: new() { 10, 10, 60, 80, 240, 220 }));
            HistoryStore.WriteSession(entry, session);
            var back = HistoryStore.ReadSession(entry)!;
            Assert.Equal(session.PathArrows[0].Points, back.PathArrows[0].Points);
            Assert.Equal(session.Notes[0].Path, back.Notes[0].Path);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}

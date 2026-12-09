using MarzInk.Core;

namespace MarzInk.Tests;

public class BalloonTests
{
    private static readonly BalloonRect Body = new(400, 300, 200, 80);
    private const double W = 1920, H = 1080;

    [Theory]
    [InlineData(100, 340, BalloonSide.Left)]
    [InlineData(900, 340, BalloonSide.Right)]
    [InlineData(500, 100, BalloonSide.Top)]
    [InlineData(500, 700, BalloonSide.Bottom)]
    [InlineData(100, 290, BalloonSide.Left)]   // far left, barely above
    [InlineData(390, 100, BalloonSide.Top)]    // far above, barely left
    [InlineData(700, 480, BalloonSide.Bottom)] // as far right as below: top or bottom
    public void The_pointer_leaves_by_the_side_the_tip_is_furthest_beyond(double x, double y, BalloonSide side) =>
        Assert.Equal(side, Balloons.Tail(Body, new BalloonPoint(x, y))!.Value.Side);

    [Theory]
    [InlineData(500, 340)] // the middle
    [InlineData(400, 300)] // a corner of the box
    [InlineData(600, 380)]
    [InlineData(401, 379)]
    public void A_tip_on_the_body_has_no_pointer(double x, double y) => Assert.Null(Balloons.Tail(Body, new BalloonPoint(x, y)));

    [Theory]
    [InlineData(200, 80)]
    [InlineData(152, 48)] // the smallest balloon
    [InlineData(352, 400)]
    public void From_any_direction_the_pointer_joins_a_straight_edge_and_never_crosses_the_body(double width, double height)
    {
        var body = new BalloonRect(800, 400, width, height);
        double cx = body.X + width / 2, cy = body.Y + height / 2;
        for (int degrees = 0; degrees < 360; degrees += 3)
            foreach (var reach in new[] { 1.02, 1.3, 4.0 }) // just outside to far away
            {
                double a = degrees * Math.PI / 180, dx = Math.Cos(a), dy = Math.Sin(a);
                double edge = Math.Min(width / 2 / Math.Max(1e-9, Math.Abs(dx)), height / 2 / Math.Max(1e-9, Math.Abs(dy)));
                var tip = new BalloonPoint(cx + dx * edge * reach, cy + dy * edge * reach);
                var tail = Balloons.Tail(body, tip);
                Assert.NotNull(tail);
                var (side, from, end, to) = tail.Value;
                Assert.Equal(tip, end);
                bool bySide = side is BalloonSide.Left or BalloonSide.Right;
                double line = side switch { BalloonSide.Left => body.X, BalloonSide.Right => body.Right, BalloonSide.Top => body.Y, _ => body.Bottom };
                Assert.Equal(line, bySide ? from.X : from.Y, 6);
                Assert.Equal(line, bySide ? to.X : to.Y, 6);
                // The tip is beyond that edge's line, so the whole triangle is outside the body.
                Assert.True(side switch
                {
                    BalloonSide.Left => tip.X < line, BalloonSide.Right => tip.X > line,
                    BalloonSide.Top => tip.Y < line, _ => tip.Y > line,
                }, $"{degrees} degrees x{reach}: {side}");
                double low = (bySide ? body.Y : body.X) + Balloons.CornerRadius, high = (bySide ? body.Bottom : body.Right) - Balloons.CornerRadius;
                double p = bySide ? from.Y : from.X, q = bySide ? to.Y : to.X;
                Assert.InRange(p, low - 1e-6, high + 1e-6);
                Assert.InRange(q, low - 1e-6, high + 1e-6);
                Assert.True(q - p >= 6, "the pointer has a visible base");
            }
    }

    [Fact]
    public void The_pointer_slides_toward_the_tip_along_the_edge()
    {
        double Middle(double x) { var t = Balloons.Tail(Body, new BalloonPoint(x, 600))!.Value; return (t.A.X + t.B.X) / 2; }
        Assert.Equal(500, Middle(500), 6);
        Assert.True(Middle(420) < 500 && Middle(580) > 500);
    }

    [Fact]
    public void The_body_grows_with_the_text_between_its_limits()
    {
        Assert.Equal((Balloons.MinTextWidth + 2 * Balloons.PadX, Balloons.MinHeight), Balloons.BodySize(0, 0));
        Assert.Equal((200 + 2 * Balloons.PadX, 60 + 2 * Balloons.PadY), Balloons.BodySize(200, 60));
        Assert.Equal(Balloons.MaxTextWidth + 2 * Balloons.PadX, Balloons.BodySize(5000, 20).Width);
    }

    [Fact]
    public void A_click_puts_the_body_up_and_to_the_right_of_the_tip()
    {
        var tip = new BalloonPoint(500, 500);
        var body = Balloons.Place(tip, new BalloonPoint(503, 498), 152, 48, W, H);
        Assert.Equal(new BalloonRect(500 + Balloons.ReachX, 500 - Balloons.ReachY - 48, 152, 48), body);
    }

    [Theory]
    [InlineData(1910, 500)] // right edge
    [InlineData(500, 3)]    // top
    [InlineData(1915, 2)]   // top right corner
    [InlineData(0, 1079)]   // bottom left corner
    [InlineData(1919, 1079)]
    public void A_click_near_an_edge_stays_on_screen_and_off_the_tip(double x, double y)
    {
        var tip = new BalloonPoint(x, y);
        var body = Balloons.Place(tip, tip, 152, 48, W, H);
        AssertOnScreen(body);
        Assert.NotNull(Balloons.Tail(body, tip));
    }

    [Fact]
    public void A_drag_centers_the_body_where_it_was_released()
    {
        var body = Balloons.Place(new BalloonPoint(300, 300), new BalloonPoint(700, 520), 152, 48, W, H);
        Assert.Equal(new BalloonRect(700 - 76, 520 - 24, 152, 48), body);
    }

    [Theory]
    [InlineData(500, 500, 530, 495)]   // a short drag: the body would cover the tip
    [InlineData(500, 500, 540, 505)]
    [InlineData(500, 20, 530, 10)]     // no room above
    [InlineData(500, 1070, 530, 1078)] // no room below
    public void A_short_drag_never_covers_the_tip(double x, double y, double toX, double toY)
    {
        var tip = new BalloonPoint(x, y);
        var body = Balloons.Place(tip, new BalloonPoint(toX, toY), 152, 48, W, H);
        AssertOnScreen(body);
        Assert.NotNull(Balloons.Tail(body, tip));
    }

    [Fact]
    public void Bodies_and_tips_are_kept_on_screen()
    {
        AssertOnScreen(Balloons.Clamp(new BalloonRect(-500, -500, 200, 80), W, H));
        AssertOnScreen(Balloons.Clamp(new BalloonRect(5000, 5000, 200, 80), W, H));
        Assert.Equal(new BalloonPoint(0, H), Balloons.Clamp(new BalloonPoint(-4, 4000), W, H));
        // Too tall for the screen: the top stays visible.
        Assert.Equal(Balloons.EdgeMargin, Balloons.Clamp(new BalloonRect(100, 100, 200, 3000), W, H).Y);
    }

    [Fact]
    public void Growing_keeps_the_side_facing_the_tip_still()
    {
        var up = Balloons.Resize(Body, 300, 140, new BalloonPoint(100, 600), W, H); // tip below left
        Assert.Equal((Body.X, Body.Bottom), (up.X, up.Bottom));
        var left = Balloons.Resize(Body, 300, 140, new BalloonPoint(900, 100), W, H); // tip above right
        Assert.Equal((Body.Right, Body.Y), (left.Right, left.Y));
        AssertOnScreen(Balloons.Resize(new BalloonRect(1700, 1000, 150, 48), 352, 200, new BalloonPoint(100, 100), W, H));
    }

    private static void AssertOnScreen(BalloonRect b)
    {
        Assert.InRange(b.X, Balloons.EdgeMargin, W - Balloons.EdgeMargin - b.Width);
        Assert.InRange(b.Y, Balloons.EdgeMargin, H - Balloons.EdgeMargin - b.Height);
    }

    // ---------- Numbering and undo ----------

    private static InkBoard<string, object> Board() => new();

    [Fact]
    public void Balloons_are_numbered_in_order_and_the_numbers_close_up()
    {
        var board = Board();
        object a = new(), b = new(), c = new();
        board.Add(a); board.Add(b); board.Add(c);
        Assert.Equal((1, 2, 3), (board.NumberOf(a), board.NumberOf(b), board.NumberOf(c)));
        board.Remove(b);
        Assert.Equal((1, 0, 2), (board.NumberOf(a), board.NumberOf(b), board.NumberOf(c)));
        board.Undo(_ => true);
        Assert.Equal((1, 2, 3), (board.NumberOf(a), board.NumberOf(b), board.NumberOf(c)));
    }

    [Fact]
    public void Undo_takes_back_strokes_and_balloons_newest_first()
    {
        var board = Board();
        object a = new();
        board.Drew("first");
        board.Add(a);
        board.Drew("second");
        board.Remove(a);
        Assert.Equal(new InkUndone<string, object>(null, a, true), board.Undo(_ => true));
        Assert.Equal(new InkUndone<string, object>("second", null, false), board.Undo(_ => true));
        Assert.Equal(new InkUndone<string, object>(null, a, false), board.Undo(_ => true));
        Assert.Empty(board.Balloons);
        Assert.Equal(new InkUndone<string, object>("first", null, false), board.Undo(_ => true));
        Assert.Null(board.Undo(_ => true));
    }

    [Fact]
    public void Redo_brings_back_what_Undo_took_newest_undo_first()
    {
        var board = Board();
        object a = new();
        board.Drew("first");
        board.Add(a);
        board.Drew("second");
        board.Remove(a);
        for (int i = 0; i < 4; i++) board.Undo(_ => true);
        Assert.Empty(board.Balloons);
        Assert.True(board.CanRedo);
        Assert.Equal(new InkUndone<string, object>("first", null, false), board.Redo());
        Assert.Equal(new InkUndone<string, object>(null, a, true), board.Redo());
        Assert.Equal(1, board.NumberOf(a));
        Assert.Equal(new InkUndone<string, object>("second", null, false), board.Redo());
        Assert.Equal(new InkUndone<string, object>(null, a, false), board.Redo());
        Assert.Equal(0, board.NumberOf(a));
        Assert.Null(board.Redo());
        Assert.False(board.CanRedo);
        // Redone steps undo again, in the same order as before.
        Assert.Equal(new InkUndone<string, object>(null, a, true), board.Undo(_ => true));
        Assert.Equal(new InkUndone<string, object>("second", null, false), board.Undo(_ => true));
    }

    [Fact]
    public void A_redone_balloon_takes_its_old_number_back()
    {
        var board = Board();
        object a = new(), b = new(), c = new();
        board.Add(a); board.Add(b); board.Add(c);
        board.Remove(b);
        board.Undo(_ => true); // b back as 2
        board.Redo();          // b removed again
        Assert.Equal((1, 0, 2), (board.NumberOf(a), board.NumberOf(b), board.NumberOf(c)));
        board.Undo(_ => true);
        Assert.Equal((1, 2, 3), (board.NumberOf(a), board.NumberOf(b), board.NumberOf(c)));
    }

    [Fact]
    public void Anything_new_ends_the_redo_steps()
    {
        var board = Board();
        object a = new(), b = new();
        board.Drew("x");
        board.Undo(_ => true);
        board.Drew("y");
        Assert.False(board.CanRedo);
        Assert.Null(board.Redo());

        board.Add(a);
        board.Undo(_ => true);
        board.Add(b);
        Assert.Null(board.Redo());

        board.Undo(_ => true);
        board.Remove(new object()); // not on the board: nothing changes, redo stays
        Assert.True(board.CanRedo);
        board.Add(a);
        board.Remove(a);
        Assert.False(board.CanRedo);
    }

    [Fact]
    public void Forgotten_and_discarded_things_never_come_back_with_Redo()
    {
        var board = Board();
        object empty = new();
        board.Drew("short arrow");
        board.Add(empty);
        board.Undo(_ => true);
        board.Undo(_ => true);
        board.Forget("short arrow");
        board.Discard(empty);
        Assert.Null(board.Redo());
    }

    [Fact]
    public void Clear_leaves_nothing_to_redo()
    {
        var board = Board();
        board.Drew("x");
        board.Undo(_ => true);
        board.Clear();
        Assert.Null(board.Redo());
    }

    [Fact]
    public void A_discarded_balloon_leaves_no_step_and_gone_strokes_are_skipped()
    {
        var board = Board();
        object empty = new();
        board.Drew("kept");
        board.Drew("gone");
        board.Add(empty);
        board.Discard(empty);
        Assert.Equal("kept", board.Undo(s => s != "gone")!.Value.Stroke);
        Assert.Null(board.Undo(_ => true));
    }

    [Fact]
    public void Clear_leaves_nothing_to_undo()
    {
        var board = Board();
        board.Add(new object());
        board.Drew("x");
        board.Clear();
        Assert.Empty(board.Balloons);
        Assert.Null(board.Undo(_ => true));
    }
}

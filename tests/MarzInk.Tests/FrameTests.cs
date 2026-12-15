using MarzInk.Core;

namespace MarzInk.Tests;

public class FrameTests
{
    private const double W = 1920, H = 1080;
    private static readonly BalloonRect Area = new(500, 300, 400, 200);

    /// <summary>A caption whose text needs <paramref name="ink"/> units of line length: one 20-unit line per width of it.</summary>
    private static Func<double, double> Text(double ink) =>
        width => Frames.CaptionHeight(20 * Math.Max(1, Math.Ceiling(ink / (width - 2 * Frames.PadX))));

    private static (BalloonRect Caption, CaptionSide Side) Place(BalloonRect area, double ink = 100) => Frames.Place(area, W, H, Text(ink));

    [Theory]
    [InlineData(120, 45, 620, 345)]
    [InlineData(-900, 45, Frames.Margin, 345)]
    [InlineData(2000, 45, W - Frames.Margin - 260, 345)]
    [InlineData(120, -900, 620, Frames.Margin)]
    [InlineData(120, 2000, 620, H - Frames.Margin - 80)]
    public void A_free_caption_stays_inside_the_screen(double dx, double dy, double x, double y) =>
        Assert.Equal(new BalloonRect(x, y, 260, 80), Frames.Free(Area, dx, dy, 260, 80, W, H));

    [Fact]
    public void A_free_caption_larger_than_the_screen_fits_inside_the_margins() =>
        Assert.Equal(new BalloonRect(Frames.Margin, Frames.Margin, W - 2 * Frames.Margin, H - 2 * Frames.Margin),
            Frames.Free(Area, 120, 45, W + 50, H + 50, W, H));

    [Theory]
    [InlineData(1000, 360, 904.5, 400, 1000, 400)]
    [InlineData(140, 360, 495.5, 400, 400, 400)]
    [InlineData(570, 120, 700, 295.5, 700, 200)]
    [InlineData(570, 610, 700, 504.5, 700, 610)]
    public void A_leader_connects_the_facing_edges(double x, double y, double startX, double startY, double endX, double endY)
    {
        var ends = Frames.Leader(Area, new BalloonRect(x, y, 260, 80));
        Assert.Equal((new BalloonPoint(startX, startY), new BalloonPoint(endX, endY)), ends!.Value);
    }

    [Theory]
    [InlineData(670, 350)]
    [InlineData(902, 360)]
    [InlineData(904.5, 360)]
    public void A_caption_overlapping_or_touching_the_frame_has_no_leader(double x, double y) =>
        Assert.Null(Frames.Leader(Area, new BalloonRect(x, y, 260, 80)));

    [Fact]
    public void A_free_caption_leaves_the_marks_on_the_frame() =>
        Assert.Equal(Frames.Marks(Area, null, W, H), Frames.Marks(Area, CaptionSide.Free, W, H));

    [Theory]
    [InlineData(100, 200, 400, 500)]
    [InlineData(400, 500, 100, 200)]
    [InlineData(400, 200, 100, 500)]
    [InlineData(100, 500, 400, 200)]
    public void A_drag_marks_the_same_area_in_any_direction(double x1, double y1, double x2, double y2) =>
        Assert.Equal(new BalloonRect(100, 200, 300, 300), Frames.FromDrag(new(x1, y1), new(x2, y2), W, H));

    [Fact]
    public void A_drag_past_the_edge_keeps_the_line_on_screen()
    {
        var area = Frames.FromDrag(new(-50, -50), new(5000, 5000), W, H);
        Assert.Equal(new BalloonRect(Frames.Outline, Frames.Outline, W - 2 * Frames.Outline, H - 2 * Frames.Outline), area);
    }

    [Theory]
    [InlineData(100, 100, true)]
    [InlineData(16, 16, true)]
    [InlineData(0, 0, false)]    // a click
    [InlineData(200, 5, false)]  // a sliver
    [InlineData(5, 200, false)]
    public void A_click_or_sliver_makes_no_frame(double width, double height, bool frame) =>
        Assert.Equal(frame, Frames.IsBigEnough(Frames.FromDrag(new(300, 300), new(300 + width, 300 + height), W, H)));

    [Fact]
    public void Moving_keeps_the_size_and_stays_on_screen()
    {
        Assert.Equal(Area with { X = 40, Y = 60 }, Frames.Move(Area, 40, 60, W, H));
        Assert.Equal(Area with { X = Frames.Outline, Y = Frames.Outline }, Frames.Move(Area, -900, -900, W, H));
        Assert.Equal(Area with { X = W - Frames.Outline - Area.Width, Y = H - Frames.Outline - Area.Height }, Frames.Move(Area, 5000, 5000, W, H));
    }

    [Theory]
    [InlineData(FrameCorner.TopLeft)]
    [InlineData(FrameCorner.TopRight)]
    [InlineData(FrameCorner.BottomLeft)]
    [InlineData(FrameCorner.BottomRight)]
    public void Resizing_moves_one_corner_and_leaves_the_opposite_one(FrameCorner corner)
    {
        var opposite = corner switch
        {
            FrameCorner.TopLeft => FrameCorner.BottomRight, FrameCorner.TopRight => FrameCorner.BottomLeft,
            FrameCorner.BottomLeft => FrameCorner.TopRight, _ => FrameCorner.TopLeft,
        };
        var from = Frames.Corner(Area, corner);
        var to = new BalloonPoint(from.X + 30, from.Y - 20);
        var resized = Frames.Resize(Area, corner, to, W, H);
        Assert.Equal(to, Frames.Corner(resized, corner));
        Assert.Equal(Frames.Corner(Area, opposite), Frames.Corner(resized, opposite));

        // Dragged far past the opposite corner: it stops at the smallest size, never flips.
        var far = Frames.Corner(Area, opposite);
        var past = new BalloonPoint(far.X + (far.X - from.X), far.Y + (far.Y - from.Y));
        var smallest = Frames.Resize(Area, corner, past, W, H);
        Assert.Equal((Frames.MinSide, Frames.MinSide), (smallest.Width, smallest.Height));
        Assert.Equal(far, Frames.Corner(smallest, opposite));
    }

    [Fact]
    public void Resizing_stops_at_the_screen()
    {
        var big = Frames.Resize(Area, FrameCorner.BottomRight, new(9000, 9000), W, H);
        Assert.Equal((W - Frames.Outline, H - Frames.Outline), (big.Right, big.Bottom));
    }

    [Fact]
    public void The_caption_is_as_wide_as_the_frame_between_its_limits()
    {
        Assert.Equal(Frames.MinCaptionWidth, Frames.CaptionWidth(40, W));
        Assert.Equal(400 + 2 * Frames.Outline, Frames.CaptionWidth(400, W));
        Assert.Equal(Frames.MaxCaptionWidth, Frames.CaptionWidth(1500, W));
        Assert.Equal(200 - 2 * Frames.Margin, Frames.CaptionWidth(1500, 200)); // never wider than the screen
    }

    [Fact]
    public void The_caption_hangs_below_the_frame_lined_up_with_it()
    {
        var (caption, side) = Place(Area);
        Assert.Equal(CaptionSide.Below, side);
        Assert.Equal(new BalloonRect(Area.X - Frames.Outline, Area.Bottom + Frames.Outline, 409, Frames.MinCaptionHeight), caption);
    }

    [Fact]
    public void With_no_room_below_it_goes_above_touching_the_line()
    {
        var area = new BalloonRect(500, 900, 400, 160);
        var (caption, side) = Place(area);
        Assert.Equal(CaptionSide.Above, side);
        Assert.Equal(area.Y - Frames.Outline, caption.Bottom);
        AssertClear(area, caption);
    }

    [Fact]
    public void Growing_text_moves_it_from_below_to_above()
    {
        var area = new BalloonRect(500, 850, 400, 150); // room below for one line, not for many
        Assert.Equal(CaptionSide.Below, Place(area).Side);
        var (caption, side) = Place(area, 4000);
        Assert.Equal(CaptionSide.Above, side);
        Assert.True(caption.Height > Frames.MinCaptionHeight);
        AssertClear(area, caption);
    }

    [Theory]
    [InlineData(5)]    // left edge
    [InlineData(1800)] // right edge, a narrow frame under a wider caption
    public void It_stays_on_screen_sideways(double x)
    {
        var area = new BalloonRect(x, 300, 100, 100);
        AssertClear(area, Place(area).Caption);
    }

    [Fact]
    public void Text_too_tall_for_below_and_above_widens_the_caption_first()
    {
        var area = new BalloonRect(500, 200, 100, 780); // 90 units free below, 195 above
        var (caption, side) = Place(area, 2100); // 10 lines at the narrowest, 4 at the widest
        Assert.Equal((CaptionSide.Above, Frames.MaxCaptionWidth), (side, caption.Width));
        AssertClear(area, caption);
    }

    [Fact]
    public void A_full_height_frame_gets_its_caption_beside_it()
    {
        var left = new BalloonRect(200, 10, 500, 1060);
        var (caption, side) = Place(left);
        Assert.Equal(CaptionSide.Right, side);
        Assert.Equal(left.Right + Frames.Outline, caption.X);
        AssertClear(left, caption);

        var right = new BalloonRect(1200, 10, 700, 1060);
        (caption, side) = Place(right);
        Assert.Equal(CaptionSide.Left, side);
        Assert.Equal(right.X - Frames.Outline, caption.Right);
        AssertClear(right, caption);
    }

    [Fact]
    public void A_frame_filling_the_screen_gets_its_caption_inside_at_the_bottom()
    {
        var area = new BalloonRect(10, 10, 1900, 1060);
        var (caption, side) = Place(area);
        Assert.Equal(CaptionSide.Inside, side);
        Assert.Equal(H - Frames.Margin, caption.Bottom);
        // With a little more room above than below, it comes from the top instead.
        Assert.Equal(Frames.Margin, Place(new BalloonRect(10, 30, 1900, 1045)).Caption.Y);
    }

    [Fact]
    public void It_never_covers_the_marked_area_while_there_is_room_and_is_always_on_screen()
    {
        foreach (double x in new[] { 4.5, 300, 900, 1500 })
            foreach (double y in new[] { 4.5, 200, 600, 1000 })
                foreach (double width in new[] { 20.0, 240, 600, 1400 })
                    foreach (double height in new[] { 20.0, 200, 500, 1000 })
                        foreach (double ink in new[] { 0.0, 600, 5000 })
                        {
                            var area = Frames.Move(new BalloonRect(0, 0, width, Math.Min(height, H - 9)), x, y, W, H);
                            var (c, side) = Place(area, ink);
                            string what = $"{area} ink {ink}: {side} {c}";
                            Assert.True(c.X >= Frames.Margin && c.Right <= W - Frames.Margin && c.Y >= Frames.Margin && c.Bottom <= H - Frames.Margin, what);
                            bool covers = c.X < area.Right && c.Right > area.X && c.Y < area.Bottom && c.Bottom > area.Y;
                            Assert.True(!covers || side == CaptionSide.Inside, what);
                            // Room below or above at the usual width means it is never anywhere else.
                            double tall = Text(ink)(Frames.CaptionWidth(area.Width, W));
                            if (area.Bottom + Frames.Outline + tall <= H - Frames.Margin) Assert.Equal(CaptionSide.Below, side);
                            else if (area.Y - Frames.Outline - tall >= Frames.Margin) Assert.Equal(CaptionSide.Above, side);
                        }
    }

    [Theory]
    [InlineData(CaptionSide.Below)]
    [InlineData(CaptionSide.Above)]
    [InlineData(CaptionSide.Right)]
    [InlineData(null)]
    public void The_badge_and_cross_stay_off_the_area_and_the_caption(CaptionSide? side)
    {
        foreach (double width in new[] { Frames.MinSide, 40, 400 })
        {
            var area = new BalloonRect(500, 300, width, 200);
            var (badge, cross) = Frames.Marks(area, side, W, H);
            Assert.True(cross.X - badge.X >= Frames.BadgeRadius + Frames.CrossRadius);
            Assert.Equal(badge.Y, cross.Y);
            if (side == CaptionSide.Above) Assert.True(badge.Y - Frames.BadgeRadius >= area.Bottom);
            else Assert.True(badge.Y + Frames.BadgeRadius <= area.Y);
        }
    }

    [Theory]
    [InlineData(4.5, 4.5)]
    [InlineData(1895, 4.5)]
    [InlineData(1895, 1055)]
    public void The_badge_and_cross_stay_on_screen_and_apart_at_the_edges(double x, double y)
    {
        var (badge, cross) = Frames.Marks(new BalloonRect(x, y, 20, 20), CaptionSide.Below, W, H);
        Assert.InRange(badge.X, Frames.BadgeRadius, W - Frames.BadgeRadius);
        Assert.InRange(cross.X, Frames.CrossRadius, W - Frames.CrossRadius);
        Assert.InRange(badge.Y, Frames.BadgeRadius, H - Frames.BadgeRadius);
        Assert.True(cross.X - badge.X >= Frames.BadgeRadius + Frames.CrossRadius);
    }

    [Fact]
    public void Frames_and_balloons_share_one_numbering_and_one_undo()
    {
        var board = new InkBoard<string, object>();
        object balloon = "balloon", frame = "frame", second = "second frame";
        board.Add(balloon);
        board.Drew("stroke");
        board.Add(frame);
        board.Add(second);
        Assert.Equal((1, 2, 3), (board.NumberOf(balloon), board.NumberOf(frame), board.NumberOf(second)));
        board.Remove(frame);
        Assert.Equal(2, board.NumberOf(second));
        Assert.Equal(frame, board.Undo(_ => true)!.Value.Balloon);
        Assert.Equal((2, 3), (board.NumberOf(frame), board.NumberOf(second)));
        Assert.Equal(second, board.Undo(_ => true)!.Value.Balloon);
        Assert.Equal(frame, board.Undo(_ => true)!.Value.Balloon);
        Assert.Equal("stroke", board.Undo(_ => true)!.Value.Stroke);
    }

    private static void AssertClear(BalloonRect area, BalloonRect c)
    {
        Assert.InRange(c.X, Frames.Margin, W - Frames.Margin - c.Width);
        Assert.InRange(c.Y, Frames.Margin, H - Frames.Margin - c.Height);
        Assert.False(c.X < area.Right && c.Right > area.X && c.Y < area.Bottom && c.Bottom > area.Y, $"{c} covers {area}");
    }
}

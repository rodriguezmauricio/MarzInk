using MarzInk.Core;

namespace MarzInk.Tests;

/// <summary>Draw on screen's caption places, text colors, arrow and sticky notes.</summary>
public class InkAnnotationTests
{
    private const double W = 1920, H = 1080;
    private static readonly BalloonRect Area = new(700, 400, 300, 160);

    private static Func<double, double> OneLine => width => Frames.CaptionHeight(20);

    private static (BalloonRect Caption, CaptionSide Side) Place(TextPlace place, BalloonRect? area = null) =>
        Frames.Place(area ?? Area, W, H, OneLine, place);

    // ---------- Caption places ----------

    [Fact]
    public void Bottom_is_what_frames_always_did()
    {
        var (caption, side) = Place(TextPlace.Bottom);
        Assert.Equal(CaptionSide.Below, side);
        Assert.Equal(Area.Bottom + Frames.Outline, caption.Y, 3);
        Assert.Equal(Frames.Place(Area, W, H, OneLine), (caption, side));
    }

    [Fact]
    public void Top_goes_above_the_line()
    {
        var (caption, side) = Place(TextPlace.Top);
        Assert.Equal(CaptionSide.Above, side);
        Assert.Equal(Area.Y - Frames.Outline, caption.Bottom, 3);
    }

    [Fact]
    public void Top_goes_below_when_there_is_no_room_above()
    {
        var (caption, side) = Place(TextPlace.Top, new BalloonRect(700, 10, 300, 160));
        Assert.Equal(CaptionSide.Below, side);
        Assert.True(caption.Y >= 170);
    }

    [Fact]
    public void Bottom_goes_above_when_there_is_no_room_below()
    {
        var (_, side) = Place(TextPlace.Bottom, new BalloonRect(700, H - 180, 300, 160));
        Assert.Equal(CaptionSide.Above, side);
    }

    [Fact]
    public void Outside_goes_beside_the_frame_on_the_right()
    {
        var (caption, side) = Place(TextPlace.Outside);
        Assert.Equal(CaptionSide.Right, side);
        Assert.Equal(Area.Right + Frames.Outline, caption.X, 3);
        Assert.True(caption.Right <= W - Frames.Margin);
    }

    [Fact]
    public void Outside_goes_to_the_left_when_the_right_has_no_room()
    {
        var (caption, side) = Place(TextPlace.Outside, new BalloonRect(W - 400, 400, 380, 160));
        Assert.Equal(CaptionSide.Left, side);
        Assert.True(caption.Right <= W - 400 - Frames.Outline + 0.001);
    }

    [Fact]
    public void Outside_goes_under_when_neither_side_has_room()
    {
        var (_, side) = Place(TextPlace.Outside, new BalloonRect(20, 100, W - 40, 300));
        Assert.Equal(CaptionSide.Below, side);
    }

    [Fact]
    public void Inside_sits_in_the_middle_of_the_marked_area()
    {
        var (caption, side) = Place(TextPlace.Inside);
        Assert.Equal(CaptionSide.Inside, side);
        Assert.Equal(Area.X + Area.Width / 2, caption.X + caption.Width / 2, 3);
        Assert.Equal(Area.Y + Area.Height / 2, caption.Y + caption.Height / 2, 3);
        Assert.True(caption.Width <= Area.Width);
    }

    [Fact]
    public void Inside_stays_on_screen_for_a_frame_at_the_edge()
    {
        var (caption, _) = Place(TextPlace.Inside, new BalloonRect(0, 0, 40, 30));
        Assert.True(caption.X >= Frames.Margin && caption.Y >= Frames.Margin);
    }

    [Fact]
    public void Center_is_the_middle_of_the_screen_whatever_the_frame()
    {
        foreach (var area in new[] { Area, new BalloonRect(20, 20, 100, 60), new BalloonRect(1500, 900, 300, 100) })
        {
            var (caption, side) = Place(TextPlace.Center, area);
            Assert.Equal(CaptionSide.Center, side);
            Assert.Equal(W / 2, caption.X + caption.Width / 2, 3);
            Assert.Equal(H / 2, caption.Y + caption.Height / 2, 3);
        }
    }

    [Fact]
    public void Every_place_keeps_the_caption_on_screen()
    {
        foreach (var place in Enum.GetValues<TextPlace>())
            foreach (var area in new[] { Area, new BalloonRect(5, 5, 200, 100), new BalloonRect(W - 205, H - 105, 200, 100), new BalloonRect(10, 10, W - 20, H - 20) })
            {
                var (c, _) = Place(place, area);
                Assert.True(c.X >= Frames.Margin - 0.001 && c.Y >= Frames.Margin - 0.001 && c.Right <= W - Frames.Margin + 0.001 && c.Bottom <= H - Frames.Margin + 0.001,
                    $"{place} {area}: {c}");
            }
    }

    [Fact]
    public void The_places_cycle_through_all_five_and_back()
    {
        var seen = new List<TextPlace>();
        var place = TextPlace.Bottom;
        for (int i = 0; i < 5; i++)
        {
            seen.Add(place);
            place = InkText.NextPlace(place);
        }
        Assert.Equal(TextPlace.Bottom, place);
        Assert.Equal(5, seen.Distinct().Count());
    }

    [Fact]
    public void A_place_that_is_not_one_falls_back_to_bottom() => Assert.Equal(TextPlace.Bottom, InkText.ValidPlace((TextPlace)42));

    [Fact]
    public void The_choices_are_saved_and_a_damaged_one_is_put_right()
    {
        var s = new InkSettings { InkTextPlace = (TextPlace)99, InkTextTone = 77, InkYellowDone = true };
        InkSettings.Sanitize(s);
        Assert.Equal(TextPlace.Bottom, s.InkTextPlace);
        Assert.Equal(InkText.Tones.Length - 1, s.InkTextTone);
        var fresh = new InkSettings();
        Assert.Equal(TextPlace.Bottom, fresh.InkTextPlace);
        Assert.Equal(InkSettings.YellowTone, fresh.InkTextTone);
    }

    [Fact]
    public void Every_tool_starts_yellow_and_an_old_orange_choice_moves_once()
    {
        Assert.Equal("Yellow", InkText.ToneName(InkSettings.YellowTone));
        Assert.Equal(ScreenInk.DefaultColors[InkSettings.YellowColor], InkText.Tones[InkSettings.YellowTone]);
        Assert.Equal(InkText.Graphite, InkText.WordsOn(InkSettings.YellowTone)); // black words on the yellow box
        var old = InkSettings.Sanitize(new InkSettings { InkTextTone = 0 }); // a file from before: orange
        Assert.Equal(InkSettings.YellowTone, old.InkTextTone);
        Assert.True(old.InkYellowDone);
        old.InkTextTone = 4; // he picks blue later: it stays
        Assert.Equal(4, InkSettings.Sanitize(old).InkTextTone);
    }

    // ---------- Text colors ----------

    [Fact]
    public void Cream_and_the_five_pen_colors_are_the_choices()
    {
        Assert.Equal(6, InkText.Tones.Length);
        Assert.Equal(InkText.Cream, InkText.Tones[0]);
        Assert.Equal(ScreenInk.Colors, InkText.Tones.Skip(1));
    }

    [Fact]
    public void Contrast_matches_known_values()
    {
        Assert.Equal(21, InkText.Contrast("#000000", "#FFFFFF"), 1);
        Assert.Equal(1, InkText.Contrast("#336699", "#336699"), 3);
    }

    [Fact]
    public void Every_text_color_reads_on_graphite()
    {
        for (int i = 0; i < InkText.Tones.Length; i++)
            Assert.True(InkText.Contrast(InkText.Shown(i), InkText.Graphite) >= InkText.MinContrast, $"tone {i}: {InkText.Shown(i)}");
    }

    [Fact]
    public void A_color_that_already_reads_is_kept_and_a_dark_one_is_lightened_in_its_own_hue()
    {
        Assert.Equal(InkText.Cream, InkText.Readable(InkText.Cream));
        var red = InkText.Readable("#E81123");
        Assert.NotEqual("#E81123", red);
        var (r, g, b) = InkText.Parse(red);
        Assert.True(r > g && r > b, red);
        var blue = InkText.Readable("#0078D4");
        var (br, _, bb) = InkText.Parse(blue);
        Assert.True(bb > br, blue);
    }

    [Fact]
    public void Even_black_comes_out_readable() =>
        Assert.True(InkText.Contrast(InkText.Readable("#000000"), InkText.Graphite) >= InkText.MinContrast);

    [Fact]
    public void Tones_cycle_and_clamp()
    {
        Assert.Equal(1, InkText.NextTone(0));
        Assert.Equal(0, InkText.NextTone(InkText.Tones.Length - 1));
        Assert.Equal(0, InkText.ClampTone(-4));
        Assert.Equal(InkText.Tones.Length - 1, InkText.ClampTone(40));
    }

    // ---------- Arrow ----------

    private static BalloonPoint P(double x, double y) => new(x, y);

    [Fact]
    public void A_drag_shorter_than_the_minimum_is_no_arrow()
    {
        Assert.Null(Arrows.Shape(P(100, 100), P(103, 104), 3.5));
        Assert.False(Arrows.IsBigEnough(P(0, 0), P(5, 5)));
        Assert.True(Arrows.IsBigEnough(P(0, 0), P(20, 0)));
    }

    [Fact]
    public void The_head_is_at_the_end_and_points_along_the_drag()
    {
        var shape = Arrows.Shape(P(100, 100), P(300, 100), 3.5)!.Value;
        Assert.Equal(P(300, 100), shape.Tip);
        Assert.Equal(P(100, 100), shape.Start);
        Assert.Equal(shape.Left.X, shape.Right.X, 6); // the base of the head is square to the line
        Assert.True(shape.Left.X < 300);
        Assert.Equal(100, (shape.Left.Y + shape.Right.Y) / 2, 6);
        Assert.NotEqual(shape.Left.Y, shape.Right.Y);
    }

    [Fact]
    public void The_head_is_the_same_size_whichever_way_it_points()
    {
        double Size(BalloonPoint end)
        {
            var s = Arrows.Shape(P(500, 500), end, 3.5)!.Value;
            return Arrows.Length(s.Tip, s.Left);
        }
        double east = Size(P(700, 500)), north = Size(P(500, 300)), diagonal = Size(P(641.42, 641.42));
        Assert.Equal(east, north, 3);
        Assert.Equal(east, diagonal, 1);
    }

    [Fact]
    public void The_shaft_ends_inside_the_head_so_it_never_pokes_past_the_tip()
    {
        var shape = Arrows.Shape(P(0, 0), P(200, 0), 6)!.Value;
        Assert.True(shape.ShaftEnd.X < shape.Tip.X - 6);
        Assert.True(shape.ShaftEnd.X > shape.Left.X);
    }

    [Fact]
    public void A_thicker_line_gets_a_bigger_head_and_a_short_arrow_a_smaller_one()
    {
        Assert.True(Arrows.HeadLength(8, 400) > Arrows.HeadLength(3.5, 400));
        Assert.True(Arrows.HeadLength(3.5, 20) <= 20 * 0.55 + 1e-9);
        Assert.True(Arrows.HeadLength(3.5, 400) >= 18);
    }

    [Fact]
    public void Shift_snaps_to_the_eight_directions_at_the_same_distance()
    {
        var start = P(100, 100);
        var flat = Arrows.Snap(start, P(300, 112));
        Assert.Equal(100, flat.Y, 6);
        Assert.Equal(Arrows.Length(start, P(300, 112)), Arrows.Length(start, flat), 6);
        var diagonal = Arrows.Snap(start, P(250, 230));
        Assert.Equal(diagonal.X - 100, diagonal.Y - 100, 6);
        var up = Arrows.Snap(start, P(95, -50));
        Assert.Equal(100, up.X, 6);
        Assert.True(up.Y < 100);
        Assert.Equal(P(100, 100), Arrows.Snap(start, start));
    }

    // ---------- Undo of a dropped arrow ----------

    [Fact]
    public void An_arrow_dragged_too_short_can_be_forgotten_so_Undo_skips_it()
    {
        var board = new InkBoard<string, string>();
        board.Drew("pen line");
        board.Drew("tiny arrow");
        board.Forget("tiny arrow");
        Assert.Equal("pen line", board.Undo(_ => true)!.Value.Stroke);
        Assert.Null(board.Undo(_ => true));
    }

    // ---------- Sticky notes ----------

    [Fact]
    public void A_note_with_little_text_is_the_smallest_square()
    {
        var (w, h) = Stickies.Size(width => 40);
        Assert.Equal(Stickies.MinSide, w);
        Assert.Equal(w, h);
    }

    [Fact]
    public void A_note_grows_a_step_at_a_time_and_stays_square()
    {
        // Text whose height shrinks as the card widens: one 20-unit line per 150 units of words.
        var (w, h) = Stickies.Size(width => 20 * Math.Ceiling(3000 / width));
        Assert.True(w > Stickies.MinSide && w < Stickies.MaxSide);
        Assert.Equal(w, h);
        Assert.Equal(0, (w - Stickies.MinSide) % Stickies.Step, 6);
        Assert.True(20 * Math.Ceiling(3000 / Stickies.TextWidth(w)) <= w - Stickies.PadTop - Stickies.PadBottom);
        Assert.True(20 * Math.Ceiling(3000 / Stickies.TextWidth(w - Stickies.Step)) > w - Stickies.Step - Stickies.PadTop - Stickies.PadBottom);
    }

    [Fact]
    public void Text_too_long_for_the_largest_square_makes_it_taller_not_cut_off()
    {
        var (w, h) = Stickies.Size(_ => 900);
        Assert.Equal(Stickies.MaxSide, w);
        Assert.Equal(900 + Stickies.PadTop + Stickies.PadBottom, h, 6);
    }

    [Fact]
    public void A_note_is_centered_on_the_pointer_and_kept_on_screen()
    {
        var card = Stickies.Place(P(500, 400), 168, 168, W, H);
        Assert.Equal(new BalloonRect(416, 316, 168, 168), card);
        var corner = Stickies.Place(P(2, 2), 168, 168, W, H);
        Assert.Equal(Balloons.EdgeMargin, corner.X);
        Assert.Equal(Balloons.EdgeMargin, corner.Y);
        var far = Stickies.Place(P(W, H), 168, 168, W, H);
        Assert.Equal(W - Balloons.EdgeMargin, far.Right, 6);
        Assert.Equal(H - Balloons.EdgeMargin, far.Bottom, 6);
    }

    [Fact]
    public void A_note_that_grows_keeps_its_corner_or_moves_back_on_screen()
    {
        var card = new BalloonRect(100, 100, 168, 168);
        var grown = Stickies.Resize(card, 204, 204, W, H);
        Assert.Equal(new BalloonRect(100, 100, 204, 204), grown);
        var atEdge = Stickies.Resize(new BalloonRect(W - 181, 100, 168, 168), 204, 204, W, H);
        Assert.Equal(W - Balloons.EdgeMargin, atEdge.Right, 6);
    }

    [Fact]
    public void Each_pen_color_has_a_paper_and_the_ink_reads_on_all_of_them()
    {
        Assert.Equal(ScreenInk.Colors.Length, Stickies.Papers.Length);
        Assert.Equal(Stickies.Papers[1], Stickies.Paper(1));
        Assert.Equal(Stickies.Papers[0], Stickies.Paper(-3));
        Assert.Equal(Stickies.Papers[^1], Stickies.Paper(30));
        foreach (var paper in Stickies.Papers)
            Assert.True(InkText.Contrast(Stickies.InkColor, paper) >= 7, paper);
    }

    // ---------- The strip of choices by a caption ----------

    private const double SW = 300, SH = 30;

    private static bool Overlaps(BalloonRect box, (double X, double Y) at) =>
        at.X < box.Right && at.X + SW > box.X && at.Y < box.Bottom && at.Y + SH > box.Y;

    [Fact]
    public void Strip_goes_just_under_the_text_box_on_its_left_edge()
    {
        var box = new BalloonRect(700, 400, 320, 40);
        var at = InkText.StripAt(box, SW, SH, W, H);
        Assert.Equal(box.X, at.X, 3);
        Assert.Equal(box.Bottom + InkText.StripGap, at.Y, 3);
    }

    [Fact]
    public void Strip_goes_above_when_asked_or_when_there_is_no_room_below()
    {
        var box = new BalloonRect(700, 400, 320, 40);
        Assert.Equal(box.Y - InkText.StripGap - SH, InkText.StripAt(box, SW, SH, W, H, preferAbove: true).Y, 3);
        var low = new BalloonRect(700, H - 50, 320, 40);
        var flipped = InkText.StripAt(low, SW, SH, W, H);
        Assert.Equal(low.Y - InkText.StripGap - SH, flipped.Y, 3);
        Assert.False(Overlaps(low, flipped));
    }

    [Fact]
    public void Strip_goes_below_when_asked_above_but_there_is_no_room()
    {
        var high = new BalloonRect(700, 10, 320, 40);
        var at = InkText.StripAt(high, SW, SH, W, H, preferAbove: true);
        Assert.Equal(high.Bottom + InkText.StripGap, at.Y, 3);
    }

    [Fact]
    public void Strip_stays_on_screen_sideways()
    {
        var right = new BalloonRect(W - 100, 400, 90, 40);
        var at = InkText.StripAt(right, SW, SH, W, H);
        Assert.Equal(W - InkText.StripGap - SW, at.X, 3);
        var left = new BalloonRect(-20, 400, 300, 40);
        Assert.Equal(InkText.StripGap, InkText.StripAt(left, SW, SH, W, H).X, 3);
    }

    [Fact]
    public void Strip_goes_beside_a_box_as_tall_as_the_screen_and_never_on_it()
    {
        var tall = new BalloonRect(200, 4, 400, H - 8);
        var at = InkText.StripAt(tall, SW, SH, W, H);
        Assert.False(Overlaps(tall, at));
        Assert.Equal(tall.Right + InkText.StripGap, at.X, 3);
        Assert.InRange(at.Y, 0, H - SH);
        var tallRight = new BalloonRect(W - 450, 4, 440, H - 8);
        var left = InkText.StripAt(tallRight, SW, SH, W, H);
        Assert.False(Overlaps(tallRight, left));
        Assert.Equal(tallRight.X - InkText.StripGap - SW, left.X, 3);
    }

    [Fact]
    public void Every_tone_has_a_name()
    {
        var names = Enumerable.Range(0, InkText.Tones.Length).Select(InkText.ToneName).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.Equal("Orange", names[0]);
    }
}

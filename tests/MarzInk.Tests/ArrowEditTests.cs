using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class ArrowEditTests
{
    private static readonly BalloonPoint From = new(100, 100), To = new(300, 100);

    [Theory]
    [InlineData(300, 100, ArrowPart.Head)]
    [InlineData(290, 108, ArrowPart.Head)]
    [InlineData(100, 100, ArrowPart.Tail)]
    [InlineData(105, 95, ArrowPart.Tail)]
    [InlineData(200, 104, ArrowPart.Body)]
    [InlineData(200, 130, ArrowPart.None)]
    [InlineData(400, 100, ArrowPart.None)]
    public void A_press_finds_the_part_under_it(double x, double y, ArrowPart part) =>
        Assert.Equal(part, Arrows.HitPart(From, To, new BalloonPoint(x, y), 4));

    [Fact]
    public void A_thick_arrow_is_easier_to_grab()
    {
        Assert.Equal(ArrowPart.None, Arrows.HitPart(From, To, new BalloonPoint(200, 112), 3));
        Assert.Equal(ArrowPart.Body, Arrows.HitPart(From, To, new BalloonPoint(200, 112), 14));
    }

    [Fact]
    public void Dragging_the_line_moves_the_whole_arrow()
    {
        var (from, to) = Arrows.Drag(ArrowPart.Body, From, To, 10, -20);
        Assert.Equal(new BalloonPoint(110, 80), from);
        Assert.Equal(new BalloonPoint(310, 80), to);
    }

    [Fact]
    public void Dragging_an_end_moves_only_that_end()
    {
        Assert.Equal((From, new BalloonPoint(310, 150)), Arrows.Drag(ArrowPart.Head, From, To, 10, 50));
        Assert.Equal((new BalloonPoint(90, 60), To), Arrows.Drag(ArrowPart.Tail, From, To, -10, -40));
    }

    [Fact]
    public void Shift_keeps_a_moved_end_straight_from_the_other()
    {
        var (_, to) = Arrows.Drag(ArrowPart.Head, From, To, 0, 12, snap: true);
        Assert.Equal(100, to.Y, 6);
        var (from, _) = Arrows.Drag(ArrowPart.Tail, From, To, 0, 8, snap: true);
        Assert.Equal(100, from.Y, 6);
    }

    [Fact]
    public void Distance_to_the_line_stops_at_its_ends()
    {
        Assert.Equal(5, Arrows.DistanceToLine(From, To, new BalloonPoint(200, 105)), 6);
        Assert.Equal(50, Arrows.DistanceToLine(From, To, new BalloonPoint(350, 100)), 6);
    }
}

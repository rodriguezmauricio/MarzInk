using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class BarPlaceTests
{
    private static readonly RectI Screen = new(0, 0, 1920, 1080);

    [Fact]
    public void Let_go_near_an_edge_snaps_onto_it()
    {
        Assert.Equal((0, 0), BarPlace.Snap(15, 20, 600, 60, Screen));
        Assert.Equal((1920 - 600, 1080 - 60), BarPlace.Snap(1300, 1000, 600, 60, Screen));
        Assert.Equal((4, 500), BarPlace.Snap(20, 500, 600, 60, Screen, gap: 4));
    }

    [Fact]
    public void Away_from_the_edges_it_stays_where_it_was_let_go()
    {
        Assert.Equal((400, 300), BarPlace.Snap(400, 300, 600, 60, Screen));
    }

    [Fact]
    public void It_never_leaves_the_screen()
    {
        Assert.Equal((1320, 0), BarPlace.Snap(5000, -300, 600, 60, Screen));
        var second = new RectI(1920, 0, 2560, 1440);
        Assert.Equal((1920, 0), BarPlace.Snap(1925, 10, 600, 60, second));
    }

    [Fact]
    public void A_saved_spot_must_fit_on_this_screen()
    {
        Assert.True(BarPlace.Fits(100, 100, 600, 60, Screen));
        Assert.False(BarPlace.Fits(1500, 100, 600, 60, Screen));
        Assert.False(BarPlace.Fits(-10, 100, 600, 60, Screen));
    }
}

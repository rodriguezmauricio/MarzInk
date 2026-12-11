using MarzInk.Core;

public class HitAreaTests
{
    private static readonly RoundBox Bar = new(24, 18, 400, 50, 18);
    private static readonly RoundBox Panel = new(124, 76, 200, 40, 16);

    [Fact]
    public void TheBarAndItsPanelTakeTheMouse()
    {
        Assert.True(HitArea.Takes(new[] { Bar, Panel }, 200, 40));
        Assert.True(HitArea.Takes(new[] { Bar, Panel }, 200, 90));
    }

    [Fact]
    public void TheShadowMarginLetsThePressThrough()
    {
        Assert.False(HitArea.Takes(new[] { Bar }, 10, 40)); // left of the bar, in the shadow room
        Assert.False(HitArea.Takes(new[] { Bar }, 200, 5)); // above it
        Assert.False(HitArea.Takes(new[] { Bar }, 200, 80)); // under it, no panel open
    }

    [Fact]
    public void TheEmptyCornersBesideANarrowerBoxLetThePressThrough()
    {
        // A column bar over a wide panel: beside the column, above the panel, nothing is drawn.
        var column = new RoundBox(150, 18, 50, 600, 18);
        var wide = new RoundBox(24, 626, 300, 40, 16);
        Assert.False(HitArea.Takes(new[] { column, wide }, 40, 300));
        Assert.False(HitArea.Takes(new[] { column, wide }, 300, 300));
        Assert.True(HitArea.Takes(new[] { column, wide }, 170, 300));
        Assert.True(HitArea.Takes(new[] { column, wide }, 40, 640));
    }

    [Fact]
    public void ARoundedCornerIsOnlyInsideItsCurve()
    {
        Assert.False(HitArea.Inside(Bar, 25, 19)); // the very corner, outside the curve
        Assert.True(HitArea.Inside(Bar, 24 + 18, 18 + 1)); // the top edge where the curve ends
        Assert.True(HitArea.Inside(Bar, 30, 30));
    }

    [Fact]
    public void AnEmptyBoxTakesNothing()
    {
        Assert.False(HitArea.Inside(new RoundBox(0, 0, 0, 20, 4), 0, 10));
    }
}

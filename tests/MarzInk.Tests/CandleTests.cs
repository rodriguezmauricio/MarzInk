using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class CandleTests
{
    private static List<(double X, double Y)> Line(double x0, double y0, double x1, double y1, int n = 60) =>
        Enumerable.Range(0, n + 1).Select(i => (x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n)).ToList();

    [Fact]
    public void Each_candle_opens_where_the_last_closed_no_gaps()
    {
        var candles = Candles.Along(Line(100, 500, 700, 200), 4);
        Assert.True(candles.Count > 10);
        for (int i = 1; i < candles.Count; i++) Assert.Equal(candles[i - 1].Close, candles[i].Open, 6);
    }

    [Fact]
    public void Wicks_reach_past_the_body_both_ways()
    {
        foreach (var c in Candles.Along(Line(100, 500, 700, 200), 4))
        {
            Assert.True(c.High < Math.Min(c.Open, c.Close));
            Assert.True(c.Low > Math.Max(c.Open, c.Close));
            Assert.True(Math.Abs(c.Close - c.Open) >= 1.5);
        }
    }

    [Fact]
    public void A_line_going_up_is_mostly_green_with_a_few_pullbacks()
    {
        var candles = Candles.Along(Line(100, 600, 1300, 100, 200), 4); // up on screen = price up
        int up = candles.Count(c => c.Up), down = candles.Count - up;
        Assert.True(up > down * 2, $"{up} up, {down} down");
        Assert.True(down >= 3, $"only {down} pullbacks");
        Assert.InRange(candles[^1].Close, 60, 140); // it ends near where the line ended
    }

    [Fact]
    public void The_same_line_always_gives_the_same_candles()
    {
        var a = Candles.Along(Line(50, 300, 600, 320), 6);
        var b = Candles.Along(Line(50, 300, 600, 320), 6);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Candles_follow_the_line_at_one_per_spacing()
    {
        double spacing = Candles.Spacing(4);
        var candles = Candles.Along(Line(0, 300, 600, 300), 4);
        Assert.InRange(candles.Count, (int)(600 / spacing) - 1, (int)(600 / spacing) + 1);
        Assert.Empty(Candles.Along(new List<(double, double)> { (0, 0), (2, 2) }, 4)); // a click: no candles yet
    }

    [Fact]
    public void Candle_colors_are_his_own_or_green_and_red()
    {
        try
        {
            Candles.UseColors("#ffcc00", "nope");
            Assert.Equal("#FFCC00", Candles.UpColor);
            Assert.Equal(Candles.DefaultDown, Candles.DownColor);
            var s = InkSettings.Sanitize(new InkSettings { InkCandleUp = "bad" });
            Assert.Equal(Candles.DefaultUp, s.InkCandleUp);
        }
        finally { Candles.UseColors(null, null); }
    }

    [Fact]
    public void The_candle_pen_sits_after_the_arrow_also_in_an_order_saved_before_it()
    {
        Assert.Equal(4, ToolOrder.NumberOf(ToolOrder.Default, InkTool.Candles));
        var old = new List<string> { "Pen", "Highlighter", "Arrow", "Text", "|", "Frame", "Balloon", "Note" };
        var (order, first) = ToolOrder.Layout(old);
        Assert.Equal(ToolOrder.Default, order);
        Assert.Equal(5, first);
        var shapesFirst = new List<string> { "Frame", "Balloon", "Note", "|", "Arrow", "Pen", "Highlighter", "Text" };
        var (o2, f2) = ToolOrder.Layout(shapesFirst);
        Assert.Equal(3, f2);
        Assert.Equal(InkTool.Candles, o2[4]); // right after the arrow, in the arrow's group
    }

    [Fact]
    public void Candles_stand_further_apart_with_the_same_bodies()
    {
        // 9 Dec 2026: bodies as wide as before (0.62 of the first spacing), the gap between them about two thirds wider.
        double first = 10 + 4 * 2.5;
        Assert.Equal(first * 0.62, Candles.BodyWidth(4), 6);
        double gap = Candles.Spacing(4) - Candles.BodyWidth(4), oldGap = first - first * 0.62;
        Assert.InRange(gap / oldGap, 1.6, 1.7);
    }
}

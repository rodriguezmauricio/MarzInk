using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class AverageTests
{
    private static List<Candle> Closes(params double[] closes) =>
        closes.Select((c, i) => new Candle(i * 10, c, c, c - 1, c + 1, 5)).ToList();

    [Fact]
    public void A_simple_average_is_the_mean_of_the_last_closes()
    {
        var line = Averages.Line(Closes(10, 20, 30, 40), 2, exponential: false);
        Assert.Equal(new[] { 10.0, 15, 25, 35 }, line.Select(p => p.Y));
        Assert.Equal(new[] { 0.0, 10, 20, 30 }, line.Select(p => p.X));
    }

    [Fact]
    public void An_exponential_average_starts_at_the_first_close_and_follows()
    {
        var line = Averages.Line(Closes(100, 100, 100, 200, 200, 200), 3, exponential: true);
        Assert.Equal(100, line[0].Y, 6);
        Assert.Equal(150, line[3].Y, 6); // k = 0.5
        Assert.True(line[5].Y > line[4].Y && line[5].Y < 200);
    }

    [Fact]
    public void Too_few_candles_draw_no_average()
    {
        Assert.Empty(Averages.Line(Closes(5), 9, true));
        Assert.Empty(Averages.Line(new List<Candle>(), 9, false));
    }

    [Fact]
    public void Defaults_are_ema_9_and_21_on_and_sma_50_off()
    {
        var d = InkSettings.Sanitize(new InkSettings()).InkCandleAverages;
        Assert.Equal(new[] { "EMA 9", "EMA 21", "SMA 50" }, d.Select(a => a.Name));
        Assert.Equal(new[] { true, true, false }, d.Select(a => a.On));
    }

    [Fact]
    public void Broken_averages_are_made_safe_in_place()
    {
        var mine = new AverageSpec { Period = 900, Color = "nope", On = true };
        var list = Averages.Sanitize(new[] { mine, new AverageSpec(), new AverageSpec(), new AverageSpec() });
        Assert.Equal(3, list.Count);
        Assert.Same(mine, list[0]);
        Assert.Equal(200, mine.Period);
        Assert.Equal("#4C8DF6", mine.Color);
        Assert.Equal(3, Averages.Sanitize(Array.Empty<AverageSpec>()).Count);
    }
}

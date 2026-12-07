using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class CandlePatternTests
{
    [Fact]
    public void Every_known_pattern_is_well_formed()
    {
        foreach (var p in CandlePatterns.BuiltIn)
        {
            Assert.InRange(p.Candles.Length, 2, 6);
            foreach (var c in p.Candles)
            {
                foreach (var v in new[] { c.Open, c.Close, c.High, c.Low }) Assert.InRange(v, 0, 1);
                Assert.True(c.High <= Math.Min(c.Open, c.Close) && c.Low >= Math.Max(c.Open, c.Close), p.Name);
            }
        }
    }

    [Fact]
    public void The_patterns_read_as_their_names()
    {
        var hammer = CandlePatterns.Place(CandlePatterns.Find("hammer", null)!, 300, 100, 140, 4)[^1];
        Assert.True(hammer.Low - Math.Max(hammer.Open, hammer.Close) > 2 * Math.Abs(hammer.Close - hammer.Open)); // long lower wick
        var engulf = CandlePatterns.Place(CandlePatterns.Find("Bullish engulfing", null)!, 300, 100, 140, 4);
        Assert.True(engulf[^1].Up && !engulf[^2].Up);
        Assert.True(Math.Min(engulf[^1].Open, engulf[^1].Close) < Math.Min(engulf[^2].Open, engulf[^2].Close)); // the body wraps the last one
    }

    [Fact]
    public void Stamped_patterns_have_no_gaps()
    {
        foreach (var p in CandlePatterns.BuiltIn)
        {
            var c = CandlePatterns.Place(p, 300, 100, 140, 4);
            for (int i = 1; i < c.Count; i++) Assert.Equal(c[i - 1].Close, c[i].Open, 6);
        }
    }

    [Fact]
    public void A_stamped_pattern_sits_where_it_was_placed()
    {
        var candles = CandlePatterns.Place(CandlePatterns.BuiltIn[0], 500, 200, 100, 4);
        Assert.Equal(500, (candles[0].X + candles[^1].X) / 2, 6);
        Assert.True(candles.Min(c => c.High) >= 200 - 0.01);
        Assert.True(candles.Max(c => c.Low) <= 300 + 0.01);
    }

    [Fact]
    public void His_candle_line_saves_and_comes_back_as_a_pattern()
    {
        var path = Enumerable.Range(0, 80).Select(i => (i * 5.0, 400 - i * 2.0)).ToList();
        var line = Candles.Along(path, 4);
        var mine = CandlePatterns.From("Breakout", line)!;
        Assert.Equal(Math.Min(12, line.Count), mine.Candles.Length); // the line's end, where the idea is
        var back = CandlePatterns.Load(CandlePatterns.Save(mine))!;
        Assert.Equal("Breakout", back.Name);
        Assert.Equal(mine.Candles.Length, back.Candles.Length);
        Assert.Equal(mine.Candles[0].Open, back.Candles[0].Open, 3);
        Assert.Equal(back, CandlePatterns.Find("breakout", new[] { CandlePatterns.Save(mine) }) with { }, new PatternByName());
    }

    [Fact]
    public void A_broken_saved_pattern_is_dropped()
    {
        Assert.Null(CandlePatterns.Load(new SavedPattern { Name = "x", Values = new() { 0.1, 0.2, 0.0 } }));
        Assert.Null(CandlePatterns.Load(new SavedPattern { Name = "", Values = new() { 0.1, 0.2, 0.0, 0.3 } }));
        Assert.Null(CandlePatterns.Load(new SavedPattern { Name = "x", Values = new() { 0.1, 2, 0.0, 0.3 } }));
        var s = InkSettings.Sanitize(new InkSettings { InkCandlePatterns = new() { new SavedPattern { Name = "bad" }, new SavedPattern { Name = "ok", Values = new() { 0.1, 0.5, 0, 0.6 } } } });
        Assert.Single(s.InkCandlePatterns);
    }

    [Fact]
    public void New_names_never_clash()
    {
        Assert.Equal("My pattern 1", CandlePatterns.NextName(Array.Empty<string>()));
        Assert.Equal("My pattern 3", CandlePatterns.NextName(new[] { "my pattern 1", "My pattern 2" }));
    }

    private sealed class PatternByName : IEqualityComparer<CandlePattern?>
    {
        public bool Equals(CandlePattern? a, CandlePattern? b) => a?.Name == b?.Name && a?.Candles.Length == b?.Candles.Length;
        public int GetHashCode(CandlePattern? p) => p?.Name.GetHashCode() ?? 0;
    }
}

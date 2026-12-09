using System.Text.Json;
using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class ChartTests
{
    private static List<(double X, double Y)> Line(double x0, double y0, double x1, double y1, int n = 60) =>
        Enumerable.Range(0, n + 1).Select(i => (x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n)).ToList();

    [Theory]
    [InlineData(null, ChartKind.Candles)]
    [InlineData("", ChartKind.Candles)]
    [InlineData("nonsense", ChartKind.Candles)]
    [InlineData("99", ChartKind.Candles)]
    [InlineData("Bars", ChartKind.Bars)]
    [InlineData("line", ChartKind.Line)]
    [InlineData("Area", ChartKind.Area)]
    public void Unknown_or_missing_type_reads_as_candles(string? saved, ChartKind expected) =>
        Assert.Equal(expected, Charts.Parse(saved));

    [Fact]
    public void Bounds_cover_every_wick_and_body_plus_the_pad()
    {
        var candles = Candles.Along(Line(100, 500, 700, 200), 4);
        var box = Charts.Bounds(candles, 10)!.Value;
        Assert.True(box.Top <= candles.Min(c => c.High) - 10 + 1e-9);
        Assert.True(box.Bottom >= candles.Max(c => c.Low) + 10 - 1e-9);
        Assert.True(Charts.Contains(box, candles[3].X, candles[3].Close));
        Assert.False(Charts.Contains(box, 50, 50));
        Assert.Null(Charts.Bounds(new List<Candle>(), 10));
        Assert.False(Charts.Contains(null, 0, 0));
    }

    [Fact]
    public void Close_line_starts_at_the_first_open_then_each_close()
    {
        var candles = Candles.Along(Line(100, 500, 700, 200), 4);
        var points = Charts.ClosePoints(candles);
        Assert.Equal(candles.Count + 1, points.Count);
        Assert.Equal(candles[0].Open, points[0].Y);
        for (int i = 0; i < candles.Count; i++) Assert.Equal((candles[i].X, candles[i].Close), points[i + 1]);
        Assert.True(Charts.AreaFloor(candles) > candles.Max(c => c.Low));
    }

    [Fact]
    public void Handles_include_both_ends_in_order_3_to_9()
    {
        var shortLine = Line(0, 0, 50, 0);
        var h = Charts.Handles(shortLine);
        Assert.Equal(3, h.Count);
        Assert.Equal(0, h[0]);
        Assert.Equal(shortLine.Count - 1, h[^1]);

        var longLine = Line(0, 0, 5000, 0, 400);
        var many = Charts.Handles(longLine);
        Assert.Equal(9, many.Count);
        Assert.Equal(many.OrderBy(i => i).Distinct(), many);
    }

    [Fact]
    public void Dragging_a_dot_moves_it_fully_and_leaves_the_neighbour_dots_still()
    {
        var path = Line(0, 300, 600, 300);
        var handles = Charts.Handles(path);
        int middle = handles[handles.Count / 2];
        var moved = Charts.DragHandle(path, handles, middle, 0, -100);
        Assert.Equal(200, moved[middle].Y, 6);
        foreach (var other in handles.Where(h => h != middle)) Assert.Equal(path[other], moved[other]);
        // Between a dot and its neighbour the line bends part way, never past the dot.
        int between = (middle + handles[handles.Count / 2 + 1]) / 2;
        Assert.InRange(moved[between].Y, 200, 300);
        Assert.Equal(path.Count, moved.Count);
    }

    [Fact]
    public void Dragging_the_first_dot_moves_only_its_stretch()
    {
        var path = Line(0, 300, 600, 300);
        var handles = Charts.Handles(path);
        var moved = Charts.DragHandle(path, handles, handles[0], 0, 50);
        Assert.Equal(350, moved[0].Y, 6);
        Assert.Equal(path[^1], moved[^1]);
    }

    [Fact]
    public void A_dot_that_is_not_a_handle_changes_nothing()
    {
        var path = Line(0, 300, 600, 300);
        var handles = Charts.Handles(path);
        Assert.Equal(path, Charts.DragHandle(path, handles, 7, 10, 10));
    }

    [Fact]
    public void A_kept_seed_keeps_the_same_candles_after_the_start_moves()
    {
        var path = Line(100, 500, 700, 200);
        uint seed = Candles.SeedOf(path[0]);
        var shifted = path.Select(p => (p.X, p.Y + 0.4)).ToList(); // same steps, start nudged
        var a = Candles.Along(path, 4, seed);
        var b = Candles.Along(shifted, 4, seed);
        Assert.Equal(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++) Assert.Equal(a[i].Close + 0.4, b[i].Close, 6);
        Assert.Equal(Candles.Along(path, 4), a); // null seed = from the first point, as before
    }

    [Fact]
    public void Old_history_without_type_or_seed_still_loads()
    {
        var old = JsonSerializer.Deserialize<CandleData>("{\"Points\":[1,2,3,4],\"Width\":4}")!;
        Assert.Null(old.Kind);
        Assert.Null(old.Seed);
        Assert.Equal(ChartKind.Candles, Charts.Parse(old.Kind));
        var round = JsonSerializer.Deserialize<CandleData>(JsonSerializer.Serialize(new CandleData(new() { 1, 2 }, 4, "Area", 42u)))!;
        Assert.Equal("Area", round.Kind);
        Assert.Equal(42u, round.Seed);
    }

    [Fact]
    public void Settings_keep_a_valid_chart_type()
    {
        var s = new InkSettings { InkChartKind = "weird" };
        Assert.Equal("Candles", InkSettings.Sanitize(s).InkChartKind);
    }
}

using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class ToolOrderTests
{
    [Fact]
    public void Default_is_frame_balloon_arrow_note_pen_highlighter()
    {
        var order = ToolOrder.Normalize(null);
        Assert.Equal(new[] { InkTool.Frame, InkTool.Balloon, InkTool.Arrow, InkTool.Note, InkTool.Pen, InkTool.Highlighter, InkTool.Text }, order);
        Assert.Equal(InkTool.Pen, ToolOrder.At(order, 5));
        Assert.Equal(7, ToolOrder.NumberOf(order, InkTool.Text));
        Assert.Equal(6, ToolOrder.NumberOf(order, InkTool.Highlighter));
        Assert.Null(ToolOrder.NumberOf(order, InkTool.Select));
        Assert.Null(ToolOrder.At(order, 8));
        Assert.Null(ToolOrder.At(order, 0));
    }

    [Fact]
    public void A_broken_saved_order_is_repaired()
    {
        var order = ToolOrder.Normalize(new[] { "pen", "Pen", "Nonsense", "Select", "Arrow" });
        Assert.Equal(new[] { InkTool.Pen, InkTool.Arrow, InkTool.Frame, InkTool.Balloon, InkTool.Note, InkTool.Highlighter, InkTool.Text }, order);
    }

    [Fact]
    public void Moving_a_tool_renumbers_the_others()
    {
        var moved = ToolOrder.Move(ToolOrder.Default, 4, 0); // pen to the front
        Assert.Equal(1, ToolOrder.NumberOf(moved, InkTool.Pen));
        Assert.Equal(2, ToolOrder.NumberOf(moved, InkTool.Frame));
        Assert.Equal(ToolOrder.Default, ToolOrder.Move(ToolOrder.Default, 9, 0));
        Assert.Equal(InkTool.Frame, ToolOrder.Move(ToolOrder.Default, 0, 99)[6]);
    }

    [Fact]
    public void Settings_keep_a_safe_order()
    {
        var s = InkSettings.Sanitize(new InkSettings { InkToolOrder = new() { "Highlighter" } });
        Assert.Equal(7, s.InkToolOrder.Count);
        Assert.Equal("Highlighter", s.InkToolOrder[0]);
    }

    [Theory]
    [InlineData("#F5EFE1", InkText.Graphite)]
    [InlineData("#E2A93B", InkText.Graphite)]
    [InlineData("#191B1D", InkText.Cream)]
    [InlineData("#1A2B6D", InkText.Cream)]
    public void Words_on_a_color_take_the_readable_one(string ground, string words) => Assert.Equal(words, InkText.OnColor(ground));

    [Fact]
    public void Every_note_color_gets_readable_words()
    {
        for (int i = 0; i < InkText.Tones.Length; i++)
        {
            var box = InkText.BoxColor(i);
            Assert.True(InkText.Contrast(InkText.WordsOn(i), box) >= 4.5, $"tone {i} ({box})");
        }
        Assert.Equal(InkText.Orange, InkText.NoteColor(0));
        Assert.Equal(InkText.Graphite, InkText.BoxColor(0));
        Assert.Equal(InkText.Cream, InkText.WordsOn(0));
    }

    [Fact]
    public void Arrow_head_is_longer_than_wide()
    {
        var s = Arrows.Shape(new BalloonPoint(0, 0), new BalloonPoint(300, 0), 3.5)!.Value;
        double length = s.Tip.X - s.Left.X, width = Math.Abs(s.Left.Y - s.Right.Y);
        Assert.True(length > width * 1.4, $"length {length}, width {width}");
    }
}

using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class ToolOrderTests
{
    [Fact]
    public void Default_is_the_drawing_tools_then_the_shapes()
    {
        var order = ToolOrder.Normalize(null);
        Assert.Equal(new[] { InkTool.Pen, InkTool.Highlighter, InkTool.Arrow, InkTool.Candles, InkTool.Text, InkTool.Frame, InkTool.Balloon, InkTool.Note }, order);
        Assert.Equal(InkTool.Pen, ToolOrder.At(order, 1));
        Assert.Equal(3, ToolOrder.NumberOf(order, InkTool.Arrow));
        Assert.Equal(8, ToolOrder.NumberOf(order, InkTool.Note));
        Assert.Equal(2, ToolOrder.NumberOf(order, InkTool.Highlighter));
        Assert.Null(ToolOrder.NumberOf(order, InkTool.Select));
        Assert.Null(ToolOrder.At(order, 9));
        Assert.Null(ToolOrder.At(order, 0));
    }

    [Fact]
    public void A_broken_saved_order_is_repaired()
    {
        var order = ToolOrder.Normalize(new[] { "pen", "Pen", "Nonsense", "Select", "Arrow" });
        Assert.Equal(new[] { InkTool.Pen, InkTool.Arrow, InkTool.Candles, InkTool.Highlighter, InkTool.Text, InkTool.Frame, InkTool.Balloon, InkTool.Note }, order);
    }

    [Fact]
    public void The_old_default_saved_in_settings_becomes_the_new_one()
    {
        Assert.Equal(ToolOrder.Default, ToolOrder.Normalize(ToolOrder.Names(ToolOrder.OldDefault)));
        var saved = InkSettings.Sanitize(new InkSettings { InkToolOrder = ToolOrder.Names(ToolOrder.OldDefault) }).InkToolOrder;
        Assert.Equal(1, ToolOrder.NumberOf(ToolOrder.Normalize(saved), InkTool.Pen));
    }

    [Fact]
    public void A_mixed_order_is_kept_in_two_groups_led_by_the_first_tools_group()
    {
        var order = ToolOrder.Normalize(new[] { "Note", "Text", "Frame", "Arrow", "Balloon", "Pen", "Highlighter" });
        Assert.Equal(new[] { InkTool.Note, InkTool.Frame, InkTool.Balloon, InkTool.Text, InkTool.Arrow, InkTool.Candles, InkTool.Pen, InkTool.Highlighter }, order);
    }

    [Fact]
    public void Swapping_the_groups_moves_the_numbers_with_them()
    {
        var (swapped, first) = ToolOrder.SwapGroups(ToolOrder.Default, ToolOrder.DefaultFirst);
        Assert.Equal(3, first);
        Assert.Equal(1, ToolOrder.NumberOf(swapped, InkTool.Frame));
        Assert.Equal(2, ToolOrder.NumberOf(swapped, InkTool.Balloon));
        Assert.Equal(4, ToolOrder.NumberOf(swapped, InkTool.Pen));
        var back = ToolOrder.Layout(ToolOrder.Names(swapped, first));
        Assert.Equal(swapped, back.Order);
        Assert.Equal(first, back.First);
        Assert.Equal(ToolOrder.Default, ToolOrder.SwapGroups(swapped, first).Order);
    }

    [Fact]
    public void Swapping_two_tools_swaps_their_numbers()
    {
        var (swapped, _) = ToolOrder.SwapGroups(ToolOrder.Default, ToolOrder.DefaultFirst);
        var moved = ToolOrder.Move(swapped, 1, 0);
        Assert.Equal(1, ToolOrder.NumberOf(moved, InkTool.Balloon));
        Assert.Equal(2, ToolOrder.NumberOf(moved, InkTool.Frame));
    }

    [Fact]
    public void A_tool_moved_to_the_other_group_stays_there()
    {
        // The arrow dragged from the drawing tools into the shapes, after the frame.
        var names = new List<string> { "Pen", "Highlighter", "Text", ToolOrder.Break, "Frame", "Arrow", "Balloon", "Note" };
        var (order, first) = ToolOrder.Layout(names);
        Assert.Equal(3, first);
        Assert.Equal(5, ToolOrder.NumberOf(order, InkTool.Arrow));
        Assert.Equal(6, ToolOrder.NumberOf(order, InkTool.Candles)); // new: it joins the arrow's group
        names.Insert(6, "Candles");
        Assert.Equal(names, ToolOrder.Names(order, first));
    }

    [Fact]
    public void Each_group_keeps_at_least_one_tool()
    {
        var (_, first) = ToolOrder.Layout(new[] { ToolOrder.Break, "Pen", "Highlighter", "Arrow", "Text", "Frame", "Balloon", "Note" });
        Assert.Equal(1, first);
        (_, first) = ToolOrder.Layout(new[] { "Pen", "Highlighter", "Arrow", "Candles", "Text", "Frame", "Balloon", "Note", ToolOrder.Break });
        Assert.Equal(7, first);
    }

    [Fact]
    public void An_order_saved_before_the_break_is_split_by_kind()
    {
        Assert.Equal(5, ToolOrder.Layout(new[] { "Text", "Arrow", "Pen", "Highlighter", "Note", "Frame", "Balloon" }).First);
        Assert.Equal(3, ToolOrder.Layout(new[] { "Note", "Frame", "Balloon", "Text", "Arrow", "Pen", "Highlighter" }).First);
        Assert.Equal(ToolOrder.DefaultFirst, ToolOrder.Layout(ToolOrder.Names(ToolOrder.OldDefault)).First);
    }

    [Fact]
    public void Every_numbered_tool_has_a_short_label()
    {
        foreach (var t in ToolOrder.Default) Assert.InRange(ToolOrder.Label(t).Length, 1, 7);
    }

    [Fact]
    public void Moving_a_tool_renumbers_the_others()
    {
        var moved = ToolOrder.Move(ToolOrder.Default, 2, 0); // arrow to the front
        Assert.Equal(1, ToolOrder.NumberOf(moved, InkTool.Arrow));
        Assert.Equal(2, ToolOrder.NumberOf(moved, InkTool.Pen));
        Assert.Equal(ToolOrder.Default, ToolOrder.Move(ToolOrder.Default, 9, 0));
        Assert.Equal(InkTool.Pen, ToolOrder.Move(ToolOrder.Default, 0, 99)[7]);
    }

    [Fact]
    public void Settings_keep_a_safe_order()
    {
        var s = InkSettings.Sanitize(new InkSettings { InkToolOrder = new() { "Highlighter" } });
        Assert.Equal(9, s.InkToolOrder.Count); // eight tools and the break between the groups
        Assert.Equal("Highlighter", s.InkToolOrder[0]);
        Assert.Equal(ToolOrder.Break, s.InkToolOrder[5]);
        Assert.Equal("Frame", s.InkToolOrder[6]);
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

using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class ToolOrderTests
{
    [Fact]
    public void Default_is_the_drawing_tools_then_the_shapes()
    {
        var order = ToolOrder.Normalize(null);
        Assert.Equal(new[] { InkTool.Pen, InkTool.Highlighter, InkTool.Arrow, InkTool.Text, InkTool.Frame, InkTool.Balloon, InkTool.Note }, order);
        Assert.Equal(InkTool.Pen, ToolOrder.At(order, 1));
        Assert.Equal(3, ToolOrder.NumberOf(order, InkTool.Arrow));
        Assert.Equal(7, ToolOrder.NumberOf(order, InkTool.Note));
        Assert.Equal(2, ToolOrder.NumberOf(order, InkTool.Highlighter));
        Assert.Null(ToolOrder.NumberOf(order, InkTool.Select));
        Assert.Null(ToolOrder.At(order, 8));
        Assert.Null(ToolOrder.At(order, 0));
    }

    [Fact]
    public void A_broken_saved_order_is_repaired()
    {
        var order = ToolOrder.Normalize(new[] { "pen", "Pen", "Nonsense", "Select", "Arrow" });
        Assert.Equal(new[] { InkTool.Pen, InkTool.Arrow, InkTool.Highlighter, InkTool.Text, InkTool.Frame, InkTool.Balloon, InkTool.Note }, order);
    }

    [Fact]
    public void The_old_default_saved_in_settings_becomes_the_new_one()
    {
        Assert.Equal(ToolOrder.Default, ToolOrder.Normalize(ToolOrder.Names(ToolOrder.OldDefault)));
        Assert.Equal(1, ToolOrder.NumberOf(InkSettings.Sanitize(new InkSettings { InkToolOrder = ToolOrder.Names(ToolOrder.OldDefault) }).InkToolOrder
            .Select(Enum.Parse<InkTool>).ToArray(), InkTool.Pen));
    }

    [Fact]
    public void A_mixed_order_is_kept_in_two_groups_led_by_the_first_tools_group()
    {
        var order = ToolOrder.Normalize(new[] { "Note", "Text", "Frame", "Arrow", "Balloon", "Pen", "Highlighter" });
        Assert.Equal(new[] { InkTool.Note, InkTool.Frame, InkTool.Balloon, InkTool.Text, InkTool.Arrow, InkTool.Pen, InkTool.Highlighter }, order);
    }

    [Fact]
    public void Swapping_the_groups_moves_the_numbers_with_them()
    {
        var swapped = ToolOrder.SwapGroups(ToolOrder.Default);
        Assert.Equal(1, ToolOrder.NumberOf(swapped, InkTool.Frame));
        Assert.Equal(2, ToolOrder.NumberOf(swapped, InkTool.Balloon));
        Assert.Equal(4, ToolOrder.NumberOf(swapped, InkTool.Pen));
        Assert.Equal(swapped, ToolOrder.Normalize(ToolOrder.Names(swapped)));
        Assert.Equal(ToolOrder.Default, ToolOrder.SwapGroups(swapped));
    }

    [Fact]
    public void Swapping_two_tools_swaps_their_numbers()
    {
        var swapped = ToolOrder.Normalize(ToolOrder.Names(ToolOrder.Move(ToolOrder.SwapGroups(ToolOrder.Default), 1, 0)));
        Assert.Equal(1, ToolOrder.NumberOf(swapped, InkTool.Balloon));
        Assert.Equal(2, ToolOrder.NumberOf(swapped, InkTool.Frame));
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
        Assert.Equal(InkTool.Pen, ToolOrder.Move(ToolOrder.Default, 0, 99)[6]);
    }

    [Fact]
    public void Settings_keep_a_safe_order()
    {
        var s = InkSettings.Sanitize(new InkSettings { InkToolOrder = new() { "Highlighter" } });
        Assert.Equal(7, s.InkToolOrder.Count);
        Assert.Equal("Highlighter", s.InkToolOrder[0]);
        Assert.Equal("Frame", s.InkToolOrder[4]);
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

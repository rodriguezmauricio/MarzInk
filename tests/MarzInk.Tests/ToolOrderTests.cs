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
        Assert.Equal(10, s.InkToolOrder.Count); // eight tools, the circle (added once with favorites) and the break
        Assert.Equal("Highlighter", s.InkToolOrder[0]);
        Assert.Equal(ToolOrder.Break, s.InkToolOrder[5]);
        Assert.Equal("Frame", s.InkToolOrder[6]);
        Assert.Equal("Circle", s.InkToolOrder[^1]);
        Assert.Equal(new List<string> { "PathArrow", "Line", "PathBubble", "Steps" }, s.InkToolsInMore);
    }

    // ---------- Favorites: only some tools on the bar, the rest in More (9 Dec 2026) ----------

    [Fact]
    public void A_bar_saved_before_favorites_keeps_every_tool_and_gains_the_circle()
    {
        var old = ToolOrder.Names(ToolOrder.Default, ToolOrder.DefaultFirst);
        var s = InkSettings.Sanitize(new InkSettings { InkToolOrder = old, InkToolsInMore = null });
        var (order, first, more) = ToolOrder.Arrange(s.InkToolOrder, s.InkToolsInMore);
        Assert.Equal(ToolOrder.Default.Append(InkTool.Circle), order);
        Assert.Equal(ToolOrder.DefaultFirst, first);
        Assert.Equal(new[] { InkTool.PathArrow, InkTool.Line, InkTool.PathBubble, InkTool.Steps }, more);
        Assert.Equal(9, ToolOrder.NumberOf(order, InkTool.Circle));
        // Sanitizing again changes nothing (the one-time move is done).
        var again = InkSettings.Sanitize(s);
        Assert.Equal(s.InkToolOrder, again.InkToolOrder);
    }

    [Fact]
    public void A_new_user_gets_a_short_bar_and_the_rest_in_more()
    {
        var s = InkSettings.NewUser();
        var (order, first, more) = ToolOrder.Arrange(s.InkToolOrder, s.InkToolsInMore);
        Assert.Equal(ToolOrder.NewUserBar, order);
        Assert.Equal(4, first);
        Assert.Equal(new[] { InkTool.PathArrow, InkTool.Candles, InkTool.Line, InkTool.PathBubble, InkTool.Steps, InkTool.Note }, more);
        Assert.Equal(ToolOrder.Catalog.Length, order.Length + more.Length);
    }

    [Fact]
    public void A_missing_settings_file_gives_the_new_user_bar()
    {
        var dir = Path.Combine(Path.GetTempPath(), "marzink-fav-" + Guid.NewGuid().ToString("N"));
        try
        {
            var s = new SettingsStore(dir).Load();
            Assert.Equal(ToolOrder.NewUserBar, ToolOrder.Arrange(s.InkToolOrder, s.InkToolsInMore).Order);
            new SettingsStore(dir).Save(s);
            var back = new SettingsStore(dir).Load();
            Assert.Equal(s.InkToolOrder, back.InkToolOrder);
            Assert.Equal(s.InkToolsInMore, back.InkToolsInMore);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void A_tool_taken_off_stays_off_and_the_numbers_close_up()
    {
        var bar = ToolOrder.NewUserBar;
        var (order, first) = ToolOrder.Toggle(bar, 4, InkTool.Highlighter);
        Assert.Equal(3, first);
        Assert.Equal(2, ToolOrder.NumberOf(order, InkTool.Arrow));
        Assert.Null(ToolOrder.NumberOf(order, InkTool.Highlighter));
        var more = ToolOrder.Catalog.Where(t => !order.Contains(t));
        var (again, f2, inMore) = ToolOrder.Arrange(ToolOrder.Names(order, first), ToolOrder.Names(more));
        Assert.Equal(order, again);
        Assert.Equal(3, f2);
        Assert.Contains(InkTool.Highlighter, inMore);
    }

    [Fact]
    public void A_starred_tool_joins_the_end_of_its_kinds_group()
    {
        var (order, first) = ToolOrder.Toggle(ToolOrder.NewUserBar, 4, InkTool.Line);
        Assert.Equal(5, first);
        Assert.Equal(5, ToolOrder.NumberOf(order, InkTool.Line)); // after text, before the shapes
        Assert.Equal(6, ToolOrder.NumberOf(order, InkTool.Frame));
        (order, first) = ToolOrder.Toggle(order, first, InkTool.Steps);
        Assert.Equal(InkTool.Steps, order[^1]);
        // With the groups swapped (shapes first), a shape still joins the shapes.
        var (swapped, sf) = ToolOrder.SwapGroups(ToolOrder.NewUserBar, 4);
        var (withSteps, wf) = ToolOrder.Toggle(swapped, sf, InkTool.Steps);
        Assert.Equal(4, wf);
        Assert.Equal(4, ToolOrder.NumberOf(withSteps, InkTool.Steps));
    }

    [Fact]
    public void The_last_tool_never_comes_off_and_an_empty_group_is_allowed()
    {
        var (order, first) = ToolOrder.Toggle(new[] { InkTool.Pen }, 1, InkTool.Pen);
        Assert.Equal(new[] { InkTool.Pen }, order);
        Assert.Equal(1, first);
        // Every shape taken off: the shapes' group is empty, the drawing tools keep their numbers.
        var (o, f, _) = ToolOrder.Arrange(new[] { "Pen", "Arrow", ToolOrder.Break }, ToolOrder.Names(ToolOrder.Catalog.Except(new[] { InkTool.Pen, InkTool.Arrow })));
        Assert.Equal(new[] { InkTool.Pen, InkTool.Arrow }, o);
        Assert.Equal(2, f);
        // Nothing on the bar at all: the pen comes back.
        var (empty, ef, emptyMore) = ToolOrder.Arrange(new[] { ToolOrder.Break }, ToolOrder.Names(ToolOrder.Catalog));
        Assert.Equal(new[] { InkTool.Pen }, empty);
        Assert.Equal(1, ef);
        Assert.DoesNotContain(InkTool.Pen, emptyMore);
    }

    [Fact]
    public void Number_keys_stop_at_nine()
    {
        var all = ToolOrder.Catalog;
        Assert.Equal(9, ToolOrder.NumberOf(all, all[8]));
        Assert.Null(ToolOrder.NumberOf(all, all[9]));
        Assert.Null(ToolOrder.At(all, 10));
        Assert.Equal(all[8], ToolOrder.At(all, 9));
    }

    [Fact]
    public void A_tool_newer_than_the_saved_lists_goes_to_more_or_the_bar()
    {
        // Lists saved before steps existed in them: steps waits in More; a tool on neither list and not new goes on the bar.
        var (order, _, more) = ToolOrder.Arrange(new[] { "Pen", ToolOrder.Break, "Frame" }, new[] { "Line", "Note" });
        Assert.Contains(InkTool.Steps, more);
        Assert.Contains(InkTool.Circle, order);
        Assert.Contains(InkTool.Note, more);
        Assert.DoesNotContain(InkTool.Line, order);
    }

    [Fact]
    public void Every_tool_in_more_has_a_name_and_a_short_label()
    {
        foreach (var t in ToolOrder.Catalog)
        {
            Assert.InRange(ToolOrder.Label(t).Length, 1, 7);
            Assert.False(string.IsNullOrWhiteSpace(ToolOrder.Name(t)));
        }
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

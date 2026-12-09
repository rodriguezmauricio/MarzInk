using MarzInk.Core;

namespace MarzInk.Tests;

public class EraserTests
{
    private static readonly HashSet<string> screen = new();

    private static InkBoard<string, string> Board(params string[] lines)
    {
        screen.Clear();
        var board = new InkBoard<string, string>();
        foreach (var l in lines) { board.Drew(l); screen.Add(l); }
        return board;
    }

    [Fact]
    public void Undo_after_a_sweep_brings_back_everything_it_took_in_one_step()
    {
        var board = Board("a", "b", "c");
        board.Erased(new[] { "a", "c" });
        screen.Remove("a"); screen.Remove("c");
        var undone = board.Undo(screen.Contains)!.Value;
        Assert.True(undone.Restored);
        Assert.Equal(new[] { "a", "c" }, undone.Erased);
        Assert.Null(undone.Stroke);
    }

    [Fact]
    public void Redo_erases_the_same_strokes_again_and_Undo_then_brings_them_back_again()
    {
        var board = Board("a");
        board.Erased(new[] { "a" });
        board.Undo(_ => true);
        var redone = board.Redo()!.Value;
        Assert.False(redone.Restored);
        Assert.Equal(new[] { "a" }, redone.Erased);
        Assert.Equal(new[] { "a" }, board.Undo(_ => true)!.Value.Erased);
    }

    [Fact]
    public void After_the_sweep_is_undone_the_next_Undo_takes_back_the_newest_stroke()
    {
        var board = Board("a", "b");
        board.Erased(new[] { "a" });
        board.Undo(_ => true);
        Assert.Equal("b", board.Undo(_ => true)!.Value.Stroke);
        Assert.Equal("a", board.Undo(_ => true)!.Value.Stroke);
    }

    [Fact]
    public void A_sweep_that_took_nothing_is_no_step()
    {
        var board = Board("a");
        board.Erased(Array.Empty<string>());
        Assert.Equal("a", board.Undo(_ => true)!.Value.Stroke);
    }

    [Fact]
    public void A_sweep_ends_what_was_left_to_redo()
    {
        var board = Board("a", "b");
        board.Undo(_ => true);
        board.Erased(new[] { "a" });
        Assert.False(board.CanRedo);
    }

    [Fact]
    public void A_forgotten_stroke_leaves_every_sweep_and_an_empty_sweep_goes()
    {
        var board = Board("a", "b");
        board.Erased(new[] { "b" });
        board.Forget("b");
        Assert.Equal("a", board.Undo(_ => true)!.Value.Stroke);
        Assert.Null(board.Undo(_ => true));
    }

    [Fact]
    public void The_eraser_has_E_and_no_number_on_the_bar()
    {
        Assert.Equal('E', KeyMap.Normalize(null)[InkAction.Eraser]);
        Assert.DoesNotContain(InkTool.Eraser, ToolOrder.Catalog);
        Assert.DoesNotContain(InkTool.Eraser, ToolOrder.Arrange(null, null).Order);
    }
}

using MarzInk.Core;

namespace MarzInk.Tests;

public sealed class EscKeyTests
{
    [Fact]
    public void Typing_is_the_first_step_even_with_every_other_state_active() =>
        Assert.Equal(EscStep.EndTyping, EscKey.Step(true, true, true, InkTool.Select, true, false));

    [Fact]
    public void An_action_is_cancelled_before_leaving_a_mode_or_tool() =>
        Assert.Equal(EscStep.CancelAction, EscKey.Step(false, true, true, InkTool.Select, true, false));

    [Fact]
    public void Shift_closes_before_leaving_use_apps_or_a_tool() =>
        Assert.Equal(EscStep.Close, EscKey.Step(false, false, true, InkTool.Select, false, true));

    [Fact]
    public void Snipping_closes_before_leaving_use_apps_or_a_tool() =>
        Assert.Equal(EscStep.Close, EscKey.Step(false, false, true, InkTool.Select, true, false));

    [Fact]
    public void Use_apps_with_Select_leaves_only_use_apps() =>
        Assert.Equal(EscStep.LeaveUseApps, EscKey.Step(false, false, true, InkTool.Select, false, false));

    [Fact]
    public void Select_goes_back_to_the_pen() =>
        Assert.Equal(EscStep.BackToPen, EscKey.Step(false, false, false, InkTool.Select, false, false));

    [Fact]
    public void Pen_puts_the_drawing_away() =>
        Assert.Equal(EscStep.PutAway, EscKey.Step(false, false, false, InkTool.Pen, false, false));

    [Fact]
    public void Highlighter_puts_the_drawing_away() =>
        Assert.Equal(EscStep.PutAway, EscKey.Step(false, false, false, InkTool.Highlighter, false, false));

    [Fact]
    public void Snipping_with_Select_closes() =>
        Assert.Equal(EscStep.Close, EscKey.Step(false, false, false, InkTool.Select, true, false));

    [Fact]
    public void Shift_with_Select_closes() =>
        Assert.Equal(EscStep.Close, EscKey.Step(false, false, false, InkTool.Select, false, true));

    [Fact]
    public void Typing_with_Shift_still_only_ends_typing() =>
        Assert.Equal(EscStep.EndTyping, EscKey.Step(true, true, true, InkTool.Select, true, true));

    [Fact]
    public void An_action_with_Shift_still_only_cancels_the_action() =>
        Assert.Equal(EscStep.CancelAction, EscKey.Step(false, true, true, InkTool.Select, true, true));

    [Theory]
    [InlineData(InkTool.Select)]
    [InlineData(InkTool.Pick)]
    [InlineData(InkTool.Balloon)]
    [InlineData(InkTool.Frame)]
    [InlineData(InkTool.Arrow)]
    [InlineData(InkTool.Note)]
    [InlineData(InkTool.Text)]
    [InlineData(InkTool.Candles)]
    [InlineData(InkTool.Circle)]
    [InlineData(InkTool.Line)]
    [InlineData(InkTool.Steps)]
    [InlineData(InkTool.PathArrow)]
    [InlineData(InkTool.PathBubble)]
    [InlineData(InkTool.Eraser)]
    public void Every_other_tool_backs_out_on_Esc_or_the_same_tool(InkTool tool)
    {
        Assert.Equal(EscStep.BackToPen, EscKey.Step(false, false, false, tool, false, false));
        Assert.True(EscKey.SameToolBacksOut(tool, tool));
    }

    [Theory]
    [InlineData(InkTool.Select, InkTool.Select, true)]
    [InlineData(InkTool.Pen, InkTool.Pen, false)]
    [InlineData(InkTool.Highlighter, InkTool.Highlighter, false)]
    [InlineData(InkTool.Select, InkTool.Pen, false)]
    public void Only_the_same_non_pen_tool_backs_out(InkTool current, InkTool asked, bool expected) =>
        Assert.Equal(expected, EscKey.SameToolBacksOut(current, asked));

    [Fact]
    public void Esc_over_another_app_is_the_pens_while_the_drawing_shows() =>
        Assert.Equal(EscRoute.Take, EscKey.Route(drawingShows: true, foregroundIsLayer: false, foregroundIsPenDialog: false, ctrl: false, alt: false, win: false));

    [Fact]
    public void The_layer_with_the_keyboard_handles_Esc_itself() =>
        Assert.Equal(EscRoute.Pass, EscKey.Route(true, foregroundIsLayer: true, false, false, false, false));

    [Fact]
    public void A_pen_dialog_keeps_its_own_Esc() =>
        Assert.Equal(EscRoute.Pass, EscKey.Route(true, false, foregroundIsPenDialog: true, false, false, false));

    [Fact]
    public void A_put_away_pen_leaves_Esc_to_the_apps() =>
        Assert.Equal(EscRoute.Pass, EscKey.Route(drawingShows: false, false, false, false, false, false));

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Esc_with_Ctrl_Alt_or_Win_is_another_shortcut(bool ctrl, bool alt, bool win) =>
        Assert.Equal(EscRoute.Pass, EscKey.Route(true, false, false, ctrl, alt, win));

    [Fact]
    public void A_put_away_drawing_waits_half_an_hour() => Assert.Equal(TimeSpan.FromMinutes(30), EscKey.PutAwayFor);
}

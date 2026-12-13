using MarzInk.Core;

namespace MarzInk.Tests;

public sealed class EscKeyTests
{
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

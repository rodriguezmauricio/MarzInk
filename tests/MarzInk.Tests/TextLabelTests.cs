using MarzInk.Core;
using Xunit;

namespace MarzInk.Tests;

public class TextLabelTests
{
    private static BalloonPoint P(double x, double y) => new(x, y);

    [Fact]
    public void A_click_types_plain_words_and_a_drag_makes_a_box()
    {
        Assert.False(TextLabels.IsBox(P(100, 100), P(110, 105)));
        Assert.True(TextLabels.IsBox(P(100, 100), P(300, 105)));
        Assert.True(TextLabels.IsBox(P(100, 100), P(102, 160)));
    }

    [Fact]
    public void A_box_is_dragged_either_way_and_stays_on_screen()
    {
        Assert.Equal(new BalloonRect(100, 50, 200, 80), TextLabels.Box(P(300, 130), P(100, 50), 1920, 1080));
        var narrow = TextLabels.Box(P(100, 100), P(110, 200), 1920, 1080);
        Assert.Equal(TextLabels.MinBoxWidth, narrow.Width);
        var edge = TextLabels.Box(P(1900, 100), P(1950, 200), 1920, 1080);
        Assert.True(edge.Right <= 1920);
    }

    [Fact]
    public void A_box_grows_with_its_words_but_never_shrinks_below_the_drag()
    {
        Assert.Equal(200, TextLabels.BoxHeight(200, 40));
        Assert.Equal(300 + 2 * TextLabels.Pad, TextLabels.BoxHeight(200, 300));
    }

    [Fact]
    public void Plain_words_wrap_before_the_screen_edge()
    {
        Assert.Equal(TextLabels.PlainWidth, TextLabels.WrapWidth(100, 1920));
        Assert.Equal(1920 - 1500 - TextLabels.Pad, TextLabels.WrapWidth(1500, 1920));
        Assert.Equal(TextLabels.MinBoxWidth, TextLabels.WrapWidth(1915, 1920));
    }

    [Fact]
    public void The_look_round_trips_through_its_words()
    {
        var look = new TextLook(Title: true, Bold: true, Underline: true, Align: TextAlign.Center);
        Assert.Equal("title bold underline center", look.ToString());
        Assert.Equal(look, TextLook.Parse(look.ToString()));
        Assert.Equal(new TextLook(), TextLook.Parse(null));
        Assert.Equal(new TextLook(Italic: true), TextLook.Parse("ITALIC nonsense"));
        Assert.Equal(TextLabels.TitleSize, TextLabels.FontSize(look));
    }

    [Fact]
    public void Text_has_its_own_letter_and_number()
    {
        Assert.Equal('X', KeyMap.Normalize(null)[InkAction.Text]);
        // An order saved before Text existed: it joins the drawing tools (and that old default is read as the new one).
        Assert.Equal(4, ToolOrder.NumberOf(ToolOrder.Normalize(new[] { "Frame", "Balloon", "Arrow", "Note", "Pen", "Highlighter" }), InkTool.Text));
    }

    [Fact]
    public void A_text_is_on_white_unless_set_to_black_and_that_is_saved()
    {
        Assert.False(new TextLook().Dark);
        Assert.Equal(TextLabels.Paper, TextLabels.Ground(new TextLook()));
        Assert.Equal(InkText.Graphite, TextLabels.Ground(new TextLook(Dark: true)));
        var look = new TextLook(Bold: true, Dark: true);
        Assert.Equal(look, TextLook.Parse(look.ToString()));
        Assert.False(TextLook.Parse("bold center").Dark); // texts saved before the choice existed come back white
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_pen_color_reads_on_both_backs(bool dark)
    {
        var look = new TextLook(Dark: dark);
        foreach (var hex in ScreenInk.DefaultColors.Append("#FFFFFF").Append("#000000").Append("#FFEB3B"))
            Assert.True(InkText.Contrast(TextLabels.Words(hex, look), TextLabels.Ground(look)) >= InkText.MinContrast, hex);
    }

    [Fact]
    public void A_new_text_sits_on_its_own_color_with_black_words_on_yellow()
    {
        Assert.True(TextLabels.Usual.Ink);
        var yellow = ScreenInk.DefaultColors[InkSettings.YellowColor];
        Assert.Equal(InkText.Graphite, TextLabels.Words(yellow, TextLabels.Usual));
        Assert.Equal(TextLabels.Usual, TextLook.Parse(TextLabels.Usual.ToString()));
        Assert.False(TextLook.Parse("bold").Ink); // older texts keep their white back
    }

    [Fact]
    public void The_back_button_goes_color_white_black_and_round()
    {
        var look = TextLabels.Usual with { Bold = true };
        var white = TextLabels.NextBack(look);
        Assert.False(white.Ink || white.Dark);
        var black = TextLabels.NextBack(white);
        Assert.True(black.Dark && !black.Ink);
        Assert.Equal(look, TextLabels.NextBack(black));
    }

    [Fact]
    public void Every_pen_color_reads_on_its_own_back()
    {
        foreach (var hex in ScreenInk.DefaultColors.Append("#FFFFFF").Append("#000000").Append("#FFEB3B"))
            Assert.True(InkText.Contrast(TextLabels.Words(hex, TextLabels.Usual), TextLabels.Ground(TextLabels.Usual, hex)) >= InkText.MinContrast, hex);
    }
}

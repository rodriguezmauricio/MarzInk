using MarzInk.Core;

namespace MarzInk.Tests;

public class ScreenInkTests
{
    [Fact]
    public void A_drag_becomes_screen_pixels_in_either_direction()
    {
        var expected = new RectI(125, 50, 250, 125);
        Assert.Equal(expected, ScreenInk.Selection(100, 40, 300, 140, 1.25, 1920, 1080));
        Assert.Equal(expected, ScreenInk.Selection(300, 140, 100, 40, 1.25, 1920, 1080)); // dragged up and left
    }

    [Fact]
    public void A_drag_past_the_edge_stops_at_the_screen()
    {
        Assert.Equal(new RectI(0, 0, 200, 100), ScreenInk.Selection(-50, -20, 200, 100, 1, 1920, 1080));
        Assert.Equal(new RectI(1800, 1000, 120, 80), ScreenInk.Selection(1800, 1000, 2500, 1500, 1, 1920, 1080));
    }

    [Theory]
    [InlineData(10, 10, 12, 200)] // a thin line
    [InlineData(10, 10, 10, 10)]  // a click
    [InlineData(-30, -30, -5, -5)] // entirely off screen
    public void A_click_or_sliver_is_not_a_selection(double x1, double y1, double x2, double y2) =>
        Assert.Null(ScreenInk.Selection(x1, y1, x2, y2, 1, 1920, 1080));

    [Theory]
    [InlineData(0, 0, 1, 0, 0)]
    [InlineData(100.9, 40.2, 1, 100, 40)] // the pixel the point is inside, not the nearest one
    [InlineData(100, 40, 1.25, 125, 50)]
    [InlineData(1536, 864, 1.25, 1919, 1079)] // the far edge is the last pixel
    [InlineData(-3, -3, 1.5, 0, 0)]
    public void A_point_picks_the_pixel_under_it(double x, double y, double scale, int px, int py) =>
        Assert.Equal((px, py), ScreenInk.PixelAt(x, y, scale, 1920, 1080));

    [Theory]
    [InlineData(100, 50, 93, 43, 15, 15, 0, 0)]     // away from the edges: the whole square, pointer pixel in the middle
    [InlineData(0, 0, 0, 0, 8, 8, 7, 7)]            // top left corner: only the lower right part is on the screen
    [InlineData(1919, 1079, 1912, 1072, 8, 8, 0, 0)] // bottom right corner
    [InlineData(3, 500, 0, 493, 11, 15, 4, 0)]
    public void The_zoom_box_reads_only_pixels_on_the_screen(int x, int y, int fromX, int fromY, int width, int height, int left, int top) =>
        Assert.Equal((new RectI(fromX, fromY, width, height), left, top), ScreenInk.LoupeSource(x, y, 1920, 1080));

    [Theory]
    [InlineData(100, 100, 124, 124)]   // below and right of the pointer
    [InlineData(950, 100, 754, 124)]   // no room on the right: left of it
    [InlineData(100, 580, 124, 336)]   // no room below: above it
    [InlineData(950, 580, 754, 336)]
    public void The_zoom_box_stays_on_the_screen_and_off_the_pointer(double px, double py, double x, double y) =>
        Assert.Equal((x, y), ScreenInk.LoupeSpot(px, py, 172, 220, 1000, 600, 24));

    [Fact]
    public void A_color_is_copied_as_a_hex_code()
    {
        Assert.Equal("#FF5B1F", ScreenInk.Hex(255, 91, 31));
        Assert.Equal("#000A00", ScreenInk.Hex(0, 10, 0));
    }

    [Fact]
    public void There_are_six_valid_colors() =>
        Assert.Equal(6, ScreenInk.Colors.Count(c => System.Text.RegularExpressions.Regex.IsMatch(c, "^#[0-9A-F]{6}$")));

    [Fact]
    public void Black_is_the_sixth_color_and_a_saved_list_of_five_gets_it()
    {
        Assert.True(ScreenInk.IsDark(ScreenInk.DefaultColors[5]));
        var saved = new[] { "#111111", "#E2A93B", "#46C97E", "#4C8DF6", "#F5EFE1" };
        var used = ScreenInk.ValidColors(saved);
        Assert.Equal(6, used.Length);
        Assert.Equal("#111111", used[0]);
        Assert.Equal(ScreenInk.DefaultColors[5], used[5]);
    }

    [Theory]
    [InlineData("#141414", true)]
    [InlineData("#000000", true)]
    [InlineData("#F5EFE1", false)]
    [InlineData("#4C8DF6", false)]
    [InlineData("nope", false)]
    public void A_dark_dot_gets_a_ring(string hex, bool dark) => Assert.Equal(dark, ScreenInk.IsDark(hex));

    [Fact]
    public void Ink_shortcuts_parse()
    {
        Assert.All(Hotkey.InkPresets, p => Assert.True(Hotkey.TryParse(p, out _)));
        Assert.Equal(Hotkey.InkDefault, Hotkey.InkPresets[0]);
    }

    [Fact]
    public void New_settings_open_Draw_on_screen_with_the_left_hand_and_the_old_shortcut_is_still_offered()
    {
        Assert.Equal("Ctrl+Alt+D", new InkSettings().InkHotkey);
        Assert.Contains("Ctrl+Alt+P", Hotkey.InkPresets);
    }

    [Theory]
    [InlineData(null, "Ctrl+Alt+D")]
    [InlineData("", "")]
    [InlineData("alt+ctrl+d", "Ctrl+Alt+D")]
    [InlineData("Ctrl+Alt+P", "Ctrl+Alt+P")] // the old default, once saved, stays
    [InlineData("junk", "Ctrl+Alt+D")]
    public void Settings_keep_a_valid_ink_shortcut(string? stored, string expected) =>
        Assert.Equal(expected, InkSettings.Sanitize(new InkSettings { InkHotkey = stored! }).InkHotkey);
}

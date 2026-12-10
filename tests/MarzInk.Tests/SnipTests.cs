using MarzInk.Core;

namespace MarzInk.Tests;

public class SnipTests
{
    private const int S = SnipKeys.VkS;

    private static SnipKeys On() => new() { Enabled = true };

    [Fact]
    public void Tap_of_win_shift_s_is_swallowed_and_opens_the_snip()
    {
        var k = On();
        var down = k.OnKey(S, true, false, win: true, ctrl: false, alt: false, shift: true, nowMs: 0);
        Assert.True(down.Swallow);
        Assert.True(down.InjectMask);
        Assert.False(down.Open);
        var up = k.OnKey(S, false, false, true, false, false, true, 150);
        Assert.True(up.Swallow);
        Assert.True(up.Open);
        Assert.False(k.Holding);
    }

    [Fact]
    public void Holding_s_for_a_second_hands_it_to_windows_once()
    {
        var k = On();
        k.OnKey(S, true, false, true, false, false, true, 0);
        var early = k.OnKey(S, true, false, true, false, false, true, 500); // first repeat
        Assert.True(early.Swallow);
        Assert.False(early.Native);
        var late = k.OnKey(S, true, false, true, false, false, true, SnipKeys.HoldMs);
        Assert.True(late.Native);
        var again = k.OnKey(S, true, false, true, false, false, true, SnipKeys.HoldMs + 33);
        Assert.False(again.Native);
        var up = k.OnKey(S, false, false, true, false, false, true, 1400);
        Assert.True(up.Swallow);
        Assert.False(up.Open); // the Snipping Tool opened instead
    }

    [Theory]
    [InlineData(false, true, false, false)] // no Win
    [InlineData(true, false, false, false)] // Win+S is Windows search
    [InlineData(true, true, true, false)]   // Ctrl too
    [InlineData(true, true, false, true)]   // Alt too
    public void Other_combinations_pass_through(bool win, bool shift, bool ctrl, bool alt)
    {
        var k = On();
        Assert.Equal(default, k.OnKey(S, true, false, win, ctrl, alt, shift, 0));
        Assert.Equal(default, k.OnKey(S, false, false, win, ctrl, alt, shift, 50));
    }

    [Fact]
    public void Off_or_injected_or_other_keys_pass_through()
    {
        var off = new SnipKeys();
        Assert.Equal(default, off.OnKey(S, true, false, true, false, false, true, 0));
        var k = On();
        Assert.Equal(default, k.OnKey(S, true, injected: true, true, false, false, true, 0));
        Assert.Equal(default, k.OnKey(0x52, true, false, true, false, false, true, 0)); // Win+Shift+R is not ours yet
    }

    [Fact]
    public void Turning_off_mid_press_still_ends_the_press()
    {
        var k = On();
        k.OnKey(S, true, false, true, false, false, true, 0);
        k.Enabled = false;
        Assert.True(k.OnKey(S, false, false, true, false, false, true, 100).Swallow);
        k.Reset();
        Assert.False(k.Holding);
    }

    [Theory]
    [InlineData("Window", SnipMode.Window)]
    [InlineData("screen", SnipMode.Screen)]
    [InlineData("Area", SnipMode.Area)]
    [InlineData("", SnipMode.Area)]
    [InlineData(null, SnipMode.Area)]
    [InlineData("Video", SnipMode.Area)]
    [InlineData("7", SnipMode.Area)]
    public void Saved_mode_names(string? name, SnipMode mode) => Assert.Equal(mode, Snip.ParseMode(name));

    [Fact]
    public void Window_mode_takes_the_topmost_window_under_the_pointer_cut_to_the_screen()
    {
        var screen = new RectI(1920, 0, 1920, 1080); // the second monitor
        var windows = new List<RectI>
        {
            new(2000, 100, 400, 300),  // a small dialog on top
            new(1800, -10, 1000, 900), // a big window behind it, hanging off to the left and top
        };
        Assert.Equal(new RectI(80, 100, 400, 300), Snip.WindowAt(windows, 2100, 200, screen));
        Assert.Equal(new RectI(0, 0, 880, 890), Snip.WindowAt(windows, 2600, 800, screen));
        Assert.Null(Snip.WindowAt(windows, 3500, 1000, screen)); // the desktop: nothing to frame
    }

    [Fact]
    public void A_window_almost_entirely_off_this_screen_is_not_offered()
    {
        var screen = new RectI(0, 0, 1920, 1080);
        var windows = new List<RectI> { new(1918, 0, 600, 400) };
        Assert.Null(Snip.WindowAt(windows, 1919, 10, screen));
    }
}

namespace MarzInk.Core;

/// <summary>What a snip copies: a dragged area, one window, or the whole screen (the Snipping Tool's modes).</summary>
public enum SnipMode { Area, Window, Screen }

/// <summary>What the hook does with one key event of Win+Shift+S (see <see cref="SnipKeys"/>).</summary>
/// <param name="Swallow">Keep the key from Windows (the Snipping Tool never sees it).</param>
/// <param name="InjectMask">Send one throwaway key, so releasing Win doesn't open Start.</param>
/// <param name="Open">A tap ended: open MarzInk's snip.</param>
/// <param name="Native">S was held: send S again so Windows opens its own Snipping Tool.</param>
public readonly record struct SnipKey(bool Swallow, bool InjectMask = false, bool Open = false, bool Native = false);

/// <summary>
/// Win+Shift+S as MarzInk's (his pick, 10 Dec 2026): a tap opens the snip bar, holding S for a second hands the keys
/// back to Windows' Snipping Tool. Pure: the hook feeds it every key and does what it says.
/// </summary>
public sealed class SnipKeys
{
    public const int VkS = 0x53;

    /// <summary>How long S stays down before it means Windows' own Snipping Tool. Past the key-repeat delay, so a repeat decides.</summary>
    public const int HoldMs = 1000;

    private bool down, native;
    private long since;

    /// <summary>Off gives Win+Shift+S back to Windows.</summary>
    public bool Enabled { get; set; }

    /// <summary>True between a swallowed S press and its release.</summary>
    public bool Holding => down;

    public SnipKey OnKey(int vk, bool keyDown, bool injected, bool win, bool ctrl, bool alt, bool shift, long nowMs)
    {
        if (vk != VkS) return default;
        if (!keyDown)
        {
            if (!down) return default;
            down = false;
            bool open = !native;
            native = false;
            return new SnipKey(true, Open: open);
        }
        if (down) // S held: its repeats
        {
            if (!native && nowMs - since >= HoldMs)
            {
                native = true;
                return new SnipKey(true, Native: true);
            }
            return new SnipKey(true);
        }
        if (!Enabled || injected || !win || !shift || ctrl || alt) return default;
        down = true;
        native = false;
        since = nowMs;
        return new SnipKey(true, InjectMask: true);
    }

    /// <summary>Forget a press in progress (the hook was removed, or the switch turned off).</summary>
    public void Reset() => down = native = false;
}

public static class Snip
{
    /// <summary>A saved mode name; anything unknown is Area.</summary>
    public static SnipMode ParseMode(string? name) =>
        Enum.TryParse(name, true, out SnipMode m) && Enum.IsDefined(m) ? m : SnipMode.Area;

    /// <summary>
    /// The window under (x, y) for Window mode: the first of <paramref name="windows"/> (top of the z-order first, in
    /// screen pixels) that holds the point, cut to <paramref name="screen"/> and given in that screen's own pixels.
    /// Null when no window is there or what is left is too small to copy.
    /// </summary>
    public static RectI? WindowAt(IReadOnlyList<RectI> windows, int x, int y, RectI screen)
    {
        foreach (var w in windows)
        {
            if (x < w.X || x >= w.Right || y < w.Y || y >= w.Bottom) continue;
            var cut = w.Intersect(screen);
            if (cut.Width < ScreenInk.MinSelection || cut.Height < ScreenInk.MinSelection) return null;
            return cut with { X = cut.X - screen.X, Y = cut.Y - screen.Y };
        }
        return null;
    }
}

namespace MarzInk.Core;

/// <summary>Where Draw on screen's bar goes: snapping to a screen's edges, and whether a saved spot still fits.</summary>
public static class BarPlace
{
    /// <summary>How close (in screen pixels) to an edge the bar has to be let go to snap onto it.</summary>
    public const int SnapDistance = 28;

    /// <summary>
    /// The bar's top left after it was let go at (<paramref name="x"/>, <paramref name="y"/>): any side within
    /// <see cref="SnapDistance"/> of the screen's edge sits on that edge (leaving <paramref name="gap"/>), and the bar
    /// is kept fully on the screen.
    /// </summary>
    public static (int X, int Y) Snap(int x, int y, int width, int height, RectI screen, int gap = 0)
    {
        int left = screen.X + gap, top = screen.Y + gap;
        int right = screen.X + screen.Width - gap - width, bottom = screen.Y + screen.Height - gap - height;
        if (Math.Abs(x - left) <= SnapDistance) x = left;
        else if (Math.Abs(x - right) <= SnapDistance) x = right;
        if (Math.Abs(y - top) <= SnapDistance) y = top;
        else if (Math.Abs(y - bottom) <= SnapDistance) y = bottom;
        return (Math.Clamp(x, screen.X, Math.Max(screen.X, screen.X + screen.Width - width)),
                Math.Clamp(y, screen.Y, Math.Max(screen.Y, screen.Y + screen.Height - height)));
    }

    /// <summary>A saved spot is used only when the bar would still be fully on this screen there.</summary>
    public static bool Fits(int x, int y, int width, int height, RectI screen) =>
        x >= screen.X && y >= screen.Y && x + width <= screen.X + screen.Width && y + height <= screen.Y + screen.Height;
}

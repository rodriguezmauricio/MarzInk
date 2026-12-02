namespace MarzInk.Core;

/// <summary>An integer rectangle in screen pixels.</summary>
public readonly record struct RectI(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;

    public RectI Intersect(RectI other)
    {
        int l = Math.Max(X, other.X), t = Math.Max(Y, other.Y);
        int r = Math.Min(Right, other.Right), b = Math.Min(Bottom, other.Bottom);
        return r > l && b > t ? new RectI(l, t, r - l, b - t) : default;
    }
}

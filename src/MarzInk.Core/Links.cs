namespace MarzInk.Core;

/// <summary>One end of a saved link: a note (frame, balloon, sticky note, text) or a shape (a step), by its place in the copy's lists.</summary>
public sealed record LinkEnd(string Kind, int Index)
{
    public const string Note = "Note", Shape = "Shape";
}

/// <summary>One saved link between two drawings, with its pen color and line width.</summary>
public sealed record LinkData(LinkEnd From, LinkEnd To, string Color, double Width);

/// <summary>
/// The pure geometry of links (his pick B, 13 Dec 2026): a dashed, curved arrow from one drawing to another that
/// follows both ends when either moves. It leaves the first drawing's edge on the side facing the second and ends on
/// the second's edge, a small gap outside both, so it never covers a frame's line or a note's words. The dot that
/// starts a link sits just outside the edge nearest the pointer, clear of a frame's own resize grips.
/// </summary>
public static class Links
{
    /// <summary>Space between an edge and the link's end, in WPF units.</summary>
    public const double Gap = 5;

    /// <summary>How far outside the edge the link dot sits.</summary>
    public const double DotOut = 14;

    public static BalloonPoint Center(BalloonRect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    /// <summary>Where the line from <paramref name="r"/>'s center toward <paramref name="toward"/> leaves its edge, <paramref name="gap"/> outside it.</summary>
    public static BalloonPoint Exit(BalloonRect r, BalloonPoint toward, double gap = Gap)
    {
        var c = Center(r);
        double dx = toward.X - c.X, dy = toward.Y - c.Y;
        if (Math.Abs(dx) < 1e-9 && Math.Abs(dy) < 1e-9) return new BalloonPoint(r.Right + gap, c.Y);
        double hw = r.Width / 2 + gap, hh = r.Height / 2 + gap;
        double t = Math.Min(Math.Abs(dx) > 1e-9 ? hw / Math.Abs(dx) : double.MaxValue, Math.Abs(dy) > 1e-9 ? hh / Math.Abs(dy) : double.MaxValue);
        return new BalloonPoint(c.X + dx * t, c.Y + dy * t);
    }

    /// <summary>Both ends of a link from <paramref name="a"/> to <paramref name="b"/>; null when the boxes overlap (no room for a line).</summary>
    public static (BalloonPoint Start, BalloonPoint End)? Ends(BalloonRect a, BalloonRect b) => Ends(a, b, Gap);

    internal static (BalloonPoint Start, BalloonPoint End)? Ends(BalloonRect a, BalloonRect b, double gap)
    {
        if (a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom) return null;
        return (Exit(a, Center(b), gap), Exit(b, Center(a), gap));
    }

    /// <summary>
    /// The two control points of the curve: it leaves and arrives along the main direction (sideways links bend
    /// horizontally, up-down links vertically), so it stays inside the box of its two ends.
    /// </summary>
    public static (BalloonPoint C1, BalloonPoint C2) Curve(BalloonPoint start, BalloonPoint end)
    {
        double dx = end.X - start.X, dy = end.Y - start.Y;
        return Math.Abs(dx) >= Math.Abs(dy)
            ? (new BalloonPoint(start.X + dx / 2, start.Y), new BalloonPoint(end.X - dx / 2, end.Y))
            : (new BalloonPoint(start.X, start.Y + dy / 2), new BalloonPoint(end.X, end.Y - dy / 2));
    }

    /// <summary>Where the link dot goes for a pointer at <paramref name="pointer"/> over <paramref name="r"/>: outside the nearest edge, level with the pointer.</summary>
    public static BalloonPoint Dot(BalloonRect r, BalloonPoint pointer)
    {
        double x = Math.Clamp(pointer.X, r.X, r.Right), y = Math.Clamp(pointer.Y, r.Y, r.Bottom);
        double left = pointer.X - r.X, right = r.Right - pointer.X, top = pointer.Y - r.Y, bottom = r.Bottom - pointer.Y;
        double nearest = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
        if (nearest == right) return new BalloonPoint(r.Right + DotOut, y);
        if (nearest == left) return new BalloonPoint(r.X - DotOut, y);
        if (nearest == bottom) return new BalloonPoint(x, r.Bottom + DotOut);
        return new BalloonPoint(x, r.Y - DotOut);
    }
}

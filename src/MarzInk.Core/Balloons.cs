namespace MarzInk.Core;

/// <summary>A point in Draw on screen: WPF units from the screen's top left.</summary>
public readonly record struct BalloonPoint(double X, double Y);

/// <summary>A balloon's body, in the same units.</summary>
public readonly record struct BalloonRect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
}

public enum BalloonSide { Left, Top, Right, Bottom }

/// <summary>The pointer: it leaves the body between <paramref name="A"/> and <paramref name="B"/> on one side and ends at the tip.</summary>
public readonly record struct BalloonTail(BalloonSide Side, BalloonPoint A, BalloonPoint Tip, BalloonPoint B);

/// <summary>The pure geometry of Draw on screen's speech balloons.</summary>
public static class Balloons
{
    /// <summary>Text wraps at the max width; the min keeps an empty balloon wide enough to type in.</summary>
    public const double MaxTextWidth = 320, MinTextWidth = 120;

    public const double PadX = 16, PadY = 13, MinHeight = 48, CornerRadius = 16, TailHalfWidth = 11, FontSize = 15;

    /// <summary>Room kept between a body and the screen's edge, so the number badge and the cross stay on screen.</summary>
    public const double EdgeMargin = 13;

    /// <summary>A shorter drag than this is a plain click.</summary>
    public const double ClickSlop = 12;

    /// <summary>Where a body goes after a plain click: this far beside and above the tip.</summary>
    public const double ReachX = 40, ReachY = 36;

    public static (double Width, double Height) BodySize(double textWidth, double textHeight) =>
        (Math.Clamp(textWidth, MinTextWidth, MaxTextWidth) + 2 * PadX, Math.Max(MinHeight, textHeight + 2 * PadY));

    public static BalloonPoint Clamp(BalloonPoint p, double screenWidth, double screenHeight) =>
        new(Math.Clamp(p.X, 0, Math.Max(0, screenWidth)), Math.Clamp(p.Y, 0, Math.Max(0, screenHeight)));

    /// <summary>The body moved back on screen. One too big for the screen keeps its top left corner visible.</summary>
    public static BalloonRect Clamp(BalloonRect body, double screenWidth, double screenHeight) => body with
    {
        X = Math.Max(EdgeMargin, Math.Min(body.X, screenWidth - EdgeMargin - body.Width)),
        Y = Math.Max(EdgeMargin, Math.Min(body.Y, screenHeight - EdgeMargin - body.Height)),
    };

    /// <summary>
    /// A new balloon's body. After a drag it's centered where the button was released; if that would cover the tip, it
    /// moves above or below it. After a plain click it goes up and to the right, or to the other side near an edge.
    /// </summary>
    public static BalloonRect Place(BalloonPoint tip, BalloonPoint release, double width, double height, double screenWidth, double screenHeight)
    {
        if (Math.Abs(release.X - tip.X) < ClickSlop && Math.Abs(release.Y - tip.Y) < ClickSlop)
        {
            double x = tip.X + ReachX, y = tip.Y - ReachY - height;
            if (x + width > screenWidth - EdgeMargin) x = tip.X - ReachX - width;
            if (y < EdgeMargin) y = tip.Y + ReachY;
            return Clamp(new BalloonRect(x, y, width, height), screenWidth, screenHeight);
        }
        var body = Clamp(new BalloonRect(release.X - width / 2, release.Y - height / 2, width, height), screenWidth, screenHeight);
        if (Tail(body, tip) != null) return body;
        double above = tip.Y - ReachY - height, below = tip.Y + ReachY;
        bool goUp = release.Y <= tip.Y ? above >= EdgeMargin : below + height > screenHeight - EdgeMargin;
        return Clamp(body with { Y = goUp ? above : below }, screenWidth, screenHeight);
    }

    /// <summary>The body at a new size, growing away from the tip so typing doesn't cover what it points at.</summary>
    public static BalloonRect Resize(BalloonRect body, double width, double height, BalloonPoint tip, double screenWidth, double screenHeight)
    {
        double x = tip.X >= body.Right ? body.Right - width : body.X;
        double y = tip.Y >= body.Bottom ? body.Bottom - height : body.Y;
        return Clamp(new BalloonRect(x, y, width, height), screenWidth, screenHeight);
    }

    /// <summary>
    /// The pointer from the body to the tip, or null when the tip is on the body. It leaves by the side the tip is
    /// furthest beyond, so it never crosses the body, from the straight part between the rounded corners, as near as
    /// it gets to the line from the body's middle to the tip.
    /// </summary>
    public static BalloonTail? Tail(BalloonRect body, BalloonPoint tip)
    {
        double outX = Math.Max(body.X - tip.X, tip.X - body.Right);
        double outY = Math.Max(body.Y - tip.Y, tip.Y - body.Bottom);
        if (outX <= 0 && outY <= 0) return null;

        bool bySide = outX > outY; // a left or right side
        var side = bySide ? (tip.X < body.X ? BalloonSide.Left : BalloonSide.Right) : (tip.Y < body.Y ? BalloonSide.Top : BalloonSide.Bottom);
        double edge = side switch { BalloonSide.Left => body.X, BalloonSide.Right => body.Right, BalloonSide.Top => body.Y, _ => body.Bottom };

        double cx = body.X + body.Width / 2, cy = body.Y + body.Height / 2;
        double t = bySide ? (edge - cx) / (tip.X - cx) : (edge - cy) / (tip.Y - cy);
        double along = bySide ? cy + (tip.Y - cy) * t : cx + (tip.X - cx) * t;

        double start = bySide ? body.Y : body.X, length = bySide ? body.Height : body.Width;
        double half = Math.Min(TailHalfWidth, Math.Max(3, (length - 2 * CornerRadius) / 2));
        double low = start + CornerRadius + half, high = start + length - CornerRadius - half;
        along = low <= high ? Math.Clamp(along, low, high) : start + length / 2;

        BalloonPoint At(double a) => bySide ? new BalloonPoint(edge, a) : new BalloonPoint(a, edge);
        return new BalloonTail(side, At(along - half), tip, At(along + half));
    }
}

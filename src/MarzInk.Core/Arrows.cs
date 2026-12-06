namespace MarzInk.Core;

/// <summary>The pieces of an arrow: a shaft that ends under the head, and the head's three corners.</summary>
public readonly record struct ArrowShape(BalloonPoint Start, BalloonPoint ShaftEnd, BalloonPoint Tip, BalloonPoint Left, BalloonPoint Right);

/// <summary>The pure geometry of Draw on screen's arrow: a drag from the start to where the head points.</summary>
public static class Arrows
{
    /// <summary>A drag shorter than this (in WPF units) makes no arrow.</summary>
    public const double MinLength = 8;

    /// <summary>A head is never longer than this share of a short arrow.</summary>
    private const double MaxHeadShare = 0.55;

    public static double Length(BalloonPoint a, BalloonPoint b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));

    public static bool IsBigEnough(BalloonPoint start, BalloonPoint end) => Length(start, end) >= MinLength;

    /// <summary>How wide the head's base is, as a share of its length: a long, slim head (it was as wide as long).</summary>
    public const double HeadWidthShare = 0.62;

    /// <summary>The head's length for a line of <paramref name="width"/>: it grows with the line, and shrinks on a short arrow.</summary>
    public static double HeadLength(double width, double arrowLength) =>
        Math.Min(Math.Clamp(width * 4.5 + 12, 18, 48), arrowLength * MaxHeadShare);

    /// <summary>
    /// The arrow from <paramref name="start"/> with its head's tip on <paramref name="end"/>, for a line
    /// <paramref name="width"/> thick; null when it is too short to be meant. The shaft stops inside the head, so the
    /// line's round end never pokes out past the tip.
    /// </summary>
    public static ArrowShape? Shape(BalloonPoint start, BalloonPoint end, double width)
    {
        double length = Length(start, end);
        if (length < MinLength) return null;
        double dx = (end.X - start.X) / length, dy = (end.Y - start.Y) / length;
        double head = HeadLength(width, length), half = head * HeadWidthShare / 2;
        var back = new BalloonPoint(end.X - dx * head, end.Y - dy * head); // the middle of the head's base
        var inside = new BalloonPoint(back.X + dx * head * 0.35, back.Y + dy * head * 0.35);
        return new ArrowShape(start, inside, end,
            new BalloonPoint(back.X - dy * half, back.Y + dx * half),
            new BalloonPoint(back.X + dy * half, back.Y - dx * half));
    }

    /// <summary>The end moved to the nearest of the eight straight directions (Shift held), at the same distance.</summary>
    public static BalloonPoint Snap(BalloonPoint start, BalloonPoint end)
    {
        double dx = end.X - start.X, dy = end.Y - start.Y, length = Math.Sqrt(dx * dx + dy * dy);
        if (length == 0) return end;
        double step = Math.PI / 4, angle = Math.Round(Math.Atan2(dy, dx) / step) * step;
        return new BalloonPoint(start.X + Math.Cos(angle) * length, start.Y + Math.Sin(angle) * length);
    }
}

namespace MarzInk.Core;

public enum FrameCorner { TopLeft, TopRight, BottomLeft, BottomRight }

/// <summary>Where a frame's caption went. <see cref="Inside"/>: there was no free room, so it covers part of the marked area.</summary>
public enum CaptionSide { Below, Above, Right, Left, Inside, Center, Free }

/// <summary>
/// The pure geometry of Draw on screen's frames: a marked area with an orange line around it and a caption attached to
/// one side. Same units and rectangle types as the speech balloons.
/// </summary>
public static class Frames
{
    /// <summary>The orange line runs outside the marked area: this far from the area to the line's outer edge.</summary>
    public const double Outline = 4.5, LineWidth = 3;

    /// <summary>A marked area is at least this wide and tall: a shorter drag makes nothing, and resizing stops here.</summary>
    public const double MinSide = 16;

    /// <summary>The caption is as wide as the frame, between these.</summary>
    public const double MinCaptionWidth = 240, MaxCaptionWidth = 560;

    public const double PadX = 14, PadY = 10, MinCaptionHeight = 40;

    /// <summary>Room kept between a caption and the screen's edge.</summary>
    public const double Margin = 4;

    public const double BadgeRadius = 11, CrossRadius = 10;

    /// <summary>A caption set Inside is as wide as the marked area less this on each side, between these widths.</summary>
    public const double InsideInset = 10, MinInsideWidth = 120, MaxInsideWidth = 360;

    /// <summary>A caption set to the screen's middle is this wide.</summary>
    public const double CenterWidth = 420;

    /// <summary>How far in from a corner, and out from the area, the number badge and the cross sit.</summary>
    private const double MarkInset = 12, MarkRise = 13;

    /// <summary>The area marked by a drag from <paramref name="a"/> to <paramref name="b"/>, in either direction, line included on screen.</summary>
    public static BalloonRect FromDrag(BalloonPoint a, BalloonPoint b, double screenWidth, double screenHeight)
    {
        double x1 = Keep(a.X, screenWidth), x2 = Keep(b.X, screenWidth), y1 = Keep(a.Y, screenHeight), y2 = Keep(b.Y, screenHeight);
        return new BalloonRect(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1), Math.Abs(y2 - y1));
    }

    public static bool IsBigEnough(BalloonRect area) => area.Width >= MinSide && area.Height >= MinSide;

    /// <summary>The area moved to (x, y), kept on screen.</summary>
    public static BalloonRect Move(BalloonRect area, double x, double y, double screenWidth, double screenHeight) => area with
    {
        X = Math.Max(Outline, Math.Min(x, screenWidth - Outline - area.Width)),
        Y = Math.Max(Outline, Math.Min(y, screenHeight - Outline - area.Height)),
    };

    /// <summary>One corner dragged to <paramref name="to"/>; the opposite corner stays. It stops at the smallest size instead of flipping.</summary>
    public static BalloonRect Resize(BalloonRect area, FrameCorner corner, BalloonPoint to, double screenWidth, double screenHeight)
    {
        double left = area.X, top = area.Y, right = area.Right, bottom = area.Bottom;
        if (corner is FrameCorner.TopLeft or FrameCorner.BottomLeft) left = Math.Min(Keep(to.X, screenWidth), right - MinSide);
        else right = Math.Max(Keep(to.X, screenWidth), left + MinSide);
        if (corner is FrameCorner.TopLeft or FrameCorner.TopRight) top = Math.Min(Keep(to.Y, screenHeight), bottom - MinSide);
        else bottom = Math.Max(Keep(to.Y, screenHeight), top + MinSide);
        return new BalloonRect(left, top, right - left, bottom - top);
    }

    /// <summary>Where a corner of the area is.</summary>
    public static BalloonPoint Corner(BalloonRect area, FrameCorner corner) => new(
        corner is FrameCorner.TopLeft or FrameCorner.BottomLeft ? area.X : area.Right,
        corner is FrameCorner.TopLeft or FrameCorner.TopRight ? area.Y : area.Bottom);

    /// <summary>The caption's width for a frame: as wide as its line, within the limits and the screen.</summary>
    public static double CaptionWidth(double areaWidth, double screenWidth) =>
        Math.Min(Math.Clamp(areaWidth + 2 * Outline, MinCaptionWidth, MaxCaptionWidth), screenWidth - 2 * Margin);

    public static double CaptionHeight(double textHeight) => Math.Max(MinCaptionHeight, textHeight + 2 * PadY);

    /// <summary>
    /// The caption's place, touching the frame's line: below it, or above it when there is no room below, lined up with
    /// the frame's left edge and kept on screen sideways. Text too tall for both first makes the caption wider, then
    /// moves it beside the frame, then across the screen. Only when nothing is free does it cover the marked area, from
    /// the edge of the screen with more room. <paramref name="heightFor"/> is the caption's height at a given width.
    /// </summary>
    public static (BalloonRect Caption, CaptionSide Side) Place(BalloonRect area, double screenWidth, double screenHeight, Func<double, double> heightFor,
        TextPlace text = TextPlace.Bottom)
    {
        double room = screenWidth - 2 * Margin;
        double usual = CaptionWidth(area.Width, screenWidth);
        double widest = Math.Min(Math.Max(usual, MaxCaptionWidth), room);
        double below = area.Bottom + Outline, above = area.Y - Outline;
        double Across(double width) => Math.Max(Margin, Math.Min(area.X - Outline, screenWidth - Margin - width));
        double Kept(double v, double size, double length) => Math.Max(Margin, Math.Min(v, size - Margin - length));

        if (text == TextPlace.Center)
        {
            double width = Math.Min(CenterWidth, room), height = heightFor(width);
            return (new BalloonRect(Kept((screenWidth - width) / 2, screenWidth, width), Kept((screenHeight - height) / 2, screenHeight, height), width, height), CaptionSide.Center);
        }
        if (text == TextPlace.Inside)
        {
            double width = Math.Min(Math.Clamp(area.Width - 2 * InsideInset, MinInsideWidth, MaxInsideWidth), room), height = heightFor(width);
            double x = area.X + (area.Width - width) / 2, y = area.Y + (area.Height - height) / 2;
            return (new BalloonRect(Kept(x, screenWidth, width), Kept(y, screenHeight, height), width, height), CaptionSide.Inside);
        }

        (BalloonRect, CaptionSide)? BelowOrAbove(double width)
        {
            double height = heightFor(width);
            var under = below + height <= screenHeight - Margin ? (new BalloonRect(Across(width), below, width, height), CaptionSide.Below) : ((BalloonRect, CaptionSide)?)null;
            var over = above - height >= Margin ? (new BalloonRect(Across(width), above - height, width, height), CaptionSide.Above) : ((BalloonRect, CaptionSide)?)null;
            return text == TextPlace.Top ? over ?? under : under ?? over;
        }

        (BalloonRect, CaptionSide)? Beside(CaptionSide side)
        {
            double start = area.Right + Outline, end = area.X - Outline;
            double free = side == CaptionSide.Right ? screenWidth - Margin - start : end - Margin;
            if (free < MinCaptionWidth) return null;
            double width = Math.Min(usual, free), height = heightFor(width);
            if (height > screenHeight - 2 * Margin) return null;
            double x = side == CaptionSide.Right ? start : end - width;
            double y = Math.Max(Margin, Math.Min(above, screenHeight - Margin - height));
            return (new BalloonRect(x, y, width, height), side);
        }

        if (text == TextPlace.Outside && (Beside(CaptionSide.Right) ?? Beside(CaptionSide.Left)) is { } beside) return beside;
        if ((BelowOrAbove(usual) ?? BelowOrAbove(widest) ?? Beside(CaptionSide.Right) ?? Beside(CaptionSide.Left) ?? BelowOrAbove(room)) is { } free)
            return free;

        double tall = heightFor(widest);
        double top = screenHeight - below >= above ? screenHeight - Margin - tall : Margin;
        return (new BalloonRect(Across(widest), Math.Max(Margin, top), widest, tall), CaptionSide.Inside);
    }

    /// <summary>The caption at an offset from the frame, kept inside the screen margins.</summary>
    public static BalloonRect Free(BalloonRect area, double dx, double dy, double width, double height, double screenWidth, double screenHeight)
    {
        width = Math.Min(width, Math.Max(0, screenWidth - 2 * Margin));
        height = Math.Min(height, Math.Max(0, screenHeight - 2 * Margin));
        return new BalloonRect(
            Math.Max(Margin, Math.Min(area.X + dx, screenWidth - Margin - width)),
            Math.Max(Margin, Math.Min(area.Y + dy, screenHeight - Margin - height)), width, height);
    }

    /// <summary>A line from the outside edge of the frame to the caption. Touching boxes leave no line.</summary>
    public static (BalloonPoint Start, BalloonPoint End)? Leader(BalloonRect area, BalloonRect caption)
    {
        var outline = new BalloonRect(area.X - Outline, area.Y - Outline, area.Width + 2 * Outline, area.Height + 2 * Outline);
        if (outline.X <= caption.Right && caption.X <= outline.Right && outline.Y <= caption.Bottom && caption.Y <= outline.Bottom)
            return null;
        return Links.Ends(outline, caption, gap: 0);
    }

    /// <summary>
    /// Centers of the number badge (near the left corner) and the cross (near the right one): on the top edge, or on the
    /// bottom edge when the caption is attached above. A free caption does not move the marks. Outside the marked
    /// area unless the screen's edge leaves no room.
    /// </summary>
    public static (BalloonPoint Badge, BalloonPoint Cross) Marks(BalloonRect area, CaptionSide? caption, double screenWidth, double screenHeight)
    {
        double y = caption == CaptionSide.Above ? area.Bottom + MarkRise : area.Y - MarkRise;
        double badgeX = area.X + MarkInset;
        // On a narrow frame the cross moves right, past the corner, rather than onto the badge.
        double crossX = Math.Max(area.Right - MarkInset, badgeX + BadgeRadius + CrossRadius + 3);
        double badge = Within(badgeX, BadgeRadius, screenWidth), cross = Within(crossX, CrossRadius, screenWidth);
        if (cross - badge < BadgeRadius + CrossRadius) badge = cross - BadgeRadius - CrossRadius - 3; // both pushed against the right edge
        return (new BalloonPoint(badge, Within(y, BadgeRadius, screenHeight)), new BalloonPoint(cross, Within(y, CrossRadius, screenHeight)));
    }

    private static double Within(double v, double radius, double size) => Math.Max(radius, Math.Min(v, size - radius));

    private static double Keep(double v, double size) => Math.Max(Outline, Math.Min(v, size - Outline));
}

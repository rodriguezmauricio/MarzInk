namespace MarzInk.Core;

/// <summary>A rounded box on the bar's window, in the window's own units.</summary>
public readonly record struct RoundBox(double X, double Y, double Width, double Height, double Radius);

/// <summary>
/// Which points of the bar's window take the mouse. The window is larger than what it shows: room for the shadow
/// around the bar, and the empty corners beside a wide panel under a narrow bar (or a column). Those points let the
/// press through to the drawing layer, so a stroke can start right beside the bar or at the screen's edge.
/// </summary>
public static class HitArea
{
    /// <summary>True when (x, y) is inside one of the boxes, rounded corners included (a corner's outside is not).</summary>
    public static bool Takes(IEnumerable<RoundBox> boxes, double x, double y) => boxes.Any(b => Inside(b, x, y));

    public static bool Inside(RoundBox b, double x, double y)
    {
        if (b.Width <= 0 || b.Height <= 0) return false;
        if (x < b.X || y < b.Y || x > b.X + b.Width || y > b.Y + b.Height) return false;
        double r = Math.Clamp(b.Radius, 0, Math.Min(b.Width, b.Height) / 2);
        if (r <= 0) return true;
        // Only the four corner squares can be outside the rounding: there, measure from the corner circle's middle.
        double cx = x < b.X + r ? b.X + r : x > b.X + b.Width - r ? b.X + b.Width - r : x;
        double cy = y < b.Y + r ? b.Y + r : y > b.Y + b.Height - r ? b.Y + b.Height - r : y;
        double dx = x - cx, dy = y - cy;
        return dx * dx + dy * dy <= r * r;
    }
}

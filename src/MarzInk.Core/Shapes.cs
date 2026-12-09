namespace MarzInk.Core;

/// <summary>What a shape stroke draws: a circle (an ellipse in the dragged box), a straight line, or a numbered step.</summary>
public enum ShapeKind { Circle, Line, Step }

/// <summary>The pure geometry of Draw on screen's circle, line and numbered steps.</summary>
public static class Shapes
{
    /// <summary>A drag shorter than this (in WPF units, the longer side) makes no circle or line.</summary>
    public const double MinSize = 6;

    /// <summary>A circle or line dragged from <paramref name="a"/> to <paramref name="b"/> is big enough to be meant.</summary>
    public static bool IsBigEnough(BalloonPoint a, BalloonPoint b) => Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y)) >= MinSize;

    /// <summary>
    /// The corner opposite <paramref name="start"/> of a circle's box. <paramref name="round"/> (Shift) makes the box
    /// square, as big as the longer side, toward where the pointer is: a perfect circle.
    /// </summary>
    public static BalloonPoint Corner(BalloonPoint start, BalloonPoint end, bool round)
    {
        if (!round) return end;
        double dx = end.X - start.X, dy = end.Y - start.Y, side = Math.Max(Math.Abs(dx), Math.Abs(dy));
        return new BalloonPoint(start.X + (dx < 0 ? -side : side), start.Y + (dy < 0 ? -side : side));
    }

    /// <summary>The box (left, top, width, height) between two corners, in any order.</summary>
    public static (double X, double Y, double Width, double Height) Box(BalloonPoint a, BalloonPoint b) =>
        (Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));

    /// <summary>A step badge's size for a line <paramref name="width"/> thick: it grows with the line size.</summary>
    public static double StepDiameter(double width) => Math.Clamp(width * 3 + 18, 24, 44);

    /// <summary>The number the next step gets: one more than the highest on screen, 1 when there is none.</summary>
    public static int NextStep(IEnumerable<int> onScreen) => onScreen.DefaultIfEmpty(0).Max() + 1;
}

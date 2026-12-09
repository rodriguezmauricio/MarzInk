namespace MarzInk.Core;

/// <summary>What a rough pen stroke, held still at its end, becomes: nothing, a straight line, a circle or an arrow.</summary>
public enum SnapKind { None, Line, Circle, Arrow }

/// <summary>
/// Hold to snap (his pick, 9 Dec 2026): draw roughly with the pen, keep the pointer still for a moment with the button
/// down, and the stroke becomes the clean shape it looks like. For a line or an arrow <c>A</c> and <c>B</c> are its
/// ends (B is the arrow's tip); for a circle they are its box's corners.
/// </summary>
public static class Snap
{
    /// <summary>How long the pointer stays still before the stroke snaps.</summary>
    public static readonly TimeSpan Hold = TimeSpan.FromMilliseconds(500);

    /// <summary>The pointer counts as still while it stays this close (WPF units) to where it stopped.</summary>
    public const double StillRadius = 3;

    /// <summary>A stroke shorter than this along its line is left as it is (a dot, a tick).</summary>
    public const double MinLength = 30;

    public readonly record struct Result(SnapKind Kind, BalloonPoint A, BalloonPoint B);

    public static Result Recognize(IReadOnlyList<BalloonPoint> stroke)
    {
        var none = new Result(SnapKind.None, default, default);
        if (stroke.Count < 3) return none;
        double length = Paths.Length(stroke);
        if (length < MinLength) return none;
        var start = stroke[0];
        var end = stroke[^1];

        // A circle: the stroke comes back near where it started and keeps about the same distance from the middle.
        double minX = stroke.Min(p => p.X), maxX = stroke.Max(p => p.X), minY = stroke.Min(p => p.Y), maxY = stroke.Max(p => p.Y);
        double w = maxX - minX, h = maxY - minY;
        if (w >= 20 && h >= 20 && Arrows.Length(start, end) <= 0.3 * Math.Max(w, h) && Math.Min(w, h) >= 0.25 * Math.Max(w, h))
        {
            double cx = (minX + maxX) / 2, cy = (minY + maxY) / 2, rx = w / 2, ry = h / 2;
            int round = stroke.Count(p =>
            {
                double d = Math.Sqrt(Math.Pow((p.X - cx) / rx, 2) + Math.Pow((p.Y - cy) / ry, 2));
                return d is >= 0.72 and <= 1.28;
            });
            if (round >= 0.85 * stroke.Count && length >= 2.4 * Math.Max(w, h))
                return new Result(SnapKind.Circle, new BalloonPoint(minX, minY), new BalloonPoint(maxX, maxY));
        }

        // A line: every point close to the straight line between the ends.
        if (IsStraight(stroke, 0, stroke.Count - 1) && Arrows.Length(start, end) >= 0.85 * length)
            return new Result(SnapKind.Line, start, end);

        // An arrow drawn in one go: a straight line out to the tip, then a short flick back for the head.
        int tip = 0;
        double far = 0;
        for (int i = 0; i < stroke.Count; i++)
        {
            double d = Arrows.Length(start, stroke[i]);
            if (d > far) { far = d; tip = i; }
        }
        if (tip > 0 && tip < stroke.Count - 1 && IsStraight(stroke, 0, tip))
        {
            double shaft = Paths.Length(stroke.Take(tip + 1).ToList()), flick = length - shaft;
            var t = stroke[tip];
            double sx = t.X - start.X, sy = t.Y - start.Y, fx = end.X - t.X, fy = end.Y - t.Y;
            double fl = Math.Sqrt(fx * fx + fy * fy), sl = Math.Sqrt(sx * sx + sy * sy);
            if (flick >= 8 && flick <= 0.6 * shaft && fl >= 6 && sl > 0)
            {
                double cos = (sx * fx + sy * fy) / (sl * fl);
                if (cos < -0.34) return new Result(SnapKind.Arrow, start, t); // turned back more than ~110 degrees
            }
        }
        return none;
    }

    /// <summary>Every point from <paramref name="from"/> to <paramref name="to"/> lies close to the line between those two.</summary>
    private static bool IsStraight(IReadOnlyList<BalloonPoint> stroke, int from, int to)
    {
        var a = stroke[from];
        var b = stroke[to];
        double chord = Arrows.Length(a, b);
        if (chord < 20) return false;
        double allowed = Math.Max(6, chord * 0.08);
        for (int i = from + 1; i < to; i++)
            if (Arrows.DistanceToLine(a, b, stroke[i]) > allowed) return false;
        return true;
    }
}

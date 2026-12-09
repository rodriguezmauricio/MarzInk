namespace MarzInk.Core;

/// <summary>
/// The pure geometry of the path tools: an arrow that follows the line you drew, and a speech bubble whose tail does.
/// A path is a list of points from where the button went down to where it came up.
/// </summary>
public static class Paths
{
    /// <summary>A path shorter than this (in WPF units, along the line) makes no path arrow.</summary>
    public const double MinLength = 14;

    /// <summary>The path's length along its points.</summary>
    public static double Length(IReadOnlyList<BalloonPoint> path)
    {
        double sum = 0;
        for (int i = 1; i < path.Count; i++) sum += Arrows.Length(path[i - 1], path[i]);
        return sum;
    }

    /// <summary>
    /// The path with points that add nothing taken out (Ramer-Douglas-Peucker): every point left is within
    /// <paramref name="tolerance"/> of the drawn line. Ends are kept. Fewer points draw smoother and save smaller.
    /// </summary>
    public static List<BalloonPoint> Simplify(IReadOnlyList<BalloonPoint> path, double tolerance = 1.5)
    {
        if (path.Count < 3) return path.ToList();
        var keep = new bool[path.Count];
        keep[0] = keep[^1] = true;
        var stack = new Stack<(int A, int B)>();
        stack.Push((0, path.Count - 1));
        while (stack.Count > 0)
        {
            var (a, b) = stack.Pop();
            double worst = 0;
            int at = -1;
            for (int i = a + 1; i < b; i++)
            {
                double d = Arrows.DistanceToLine(path[a], path[b], path[i]);
                if (d > worst) { worst = d; at = i; }
            }
            if (at < 0 || worst <= tolerance) continue;
            keep[at] = true;
            stack.Push((a, at));
            stack.Push((at, b));
        }
        return path.Where((_, i) => keep[i]).ToList();
    }

    /// <summary>The point <paramref name="distance"/> back along the path from its end (its start when the path is shorter).</summary>
    public static BalloonPoint BackFromEnd(IReadOnlyList<BalloonPoint> path, double distance)
    {
        if (path.Count == 0) return default;
        double left = distance;
        for (int i = path.Count - 1; i > 0; i--)
        {
            double step = Arrows.Length(path[i - 1], path[i]);
            if (step >= left && step > 0)
            {
                double t = left / step;
                return new BalloonPoint(path[i].X + (path[i - 1].X - path[i].X) * t, path[i].Y + (path[i - 1].Y - path[i].Y) * t);
            }
            left -= step;
        }
        return path[0];
    }

    /// <summary>The path cut <paramref name="distance"/> short of its end (at least its first point).</summary>
    public static List<BalloonPoint> TrimEnd(IReadOnlyList<BalloonPoint> path, double distance)
    {
        if (path.Count < 2) return path.ToList();
        var cut = BackFromEnd(path, distance);
        double left = distance;
        int i = path.Count - 1;
        for (; i > 0; i--)
        {
            double step = Arrows.Length(path[i - 1], path[i]);
            if (step >= left) break;
            left -= step;
        }
        var result = path.Take(Math.Max(1, i)).ToList();
        result.Add(cut);
        return result;
    }

    /// <summary>
    /// A path arrow's pieces for a line <paramref name="width"/> thick: the line to draw (stopping inside the head) and
    /// the head, pointing the way the path ends. Null when the path is too short to be meant.
    /// </summary>
    public static (List<BalloonPoint> Shaft, ArrowShape Head)? Arrow(IReadOnlyList<BalloonPoint> path, double width)
    {
        if (path.Count < 2 || Length(path) < MinLength) return null;
        double head = Arrows.HeadLength(width, Length(path));
        // The head points along the last stretch of the path, about two heads long, so a shaky last pixel can't turn it.
        var from = BackFromEnd(path, Math.Max(head * 2, Arrows.MinLength + 1));
        if (Arrows.Shape(from, path[^1], width) is not { } shape) return null;
        var tip = shape.Tip;
        double dx = tip.X - from.X, dy = tip.Y - from.Y, length = Math.Sqrt(dx * dx + dy * dy);
        // The head sits on the tip at its full size, whatever the stretch behind it measured.
        double half = head * Arrows.HeadWidthShare / 2;
        dx /= length; dy /= length;
        var back = new BalloonPoint(tip.X - dx * head, tip.Y - dy * head);
        var full = new ArrowShape(path[0], new BalloonPoint(back.X + dx * head * 0.35, back.Y + dy * head * 0.35), tip,
            new BalloonPoint(back.X - dy * half, back.Y + dx * half), new BalloonPoint(back.X + dy * half, back.Y - dx * half));
        return (TrimEnd(path, head * 0.65), full);
    }

    /// <summary>
    /// The path bent to new ends: each point moves by the start's move and the end's move, mixed by how far along the
    /// line it sits. Dragging a bubble's body or its tip then keeps the tail's curve.
    /// </summary>
    public static List<BalloonPoint> Warp(IReadOnlyList<BalloonPoint> path, BalloonPoint start, BalloonPoint end)
    {
        if (path.Count == 0) return new();
        if (path.Count == 1) return new() { start };
        double total = Length(path), along = 0;
        double sx = start.X - path[0].X, sy = start.Y - path[0].Y, ex = end.X - path[^1].X, ey = end.Y - path[^1].Y;
        var result = new List<BalloonPoint>(path.Count);
        for (int i = 0; i < path.Count; i++)
        {
            if (i > 0) along += Arrows.Length(path[i - 1], path[i]);
            double t = total > 0 ? along / total : (double)i / (path.Count - 1);
            result.Add(new BalloonPoint(path[i].X + sx * (1 - t) + ex * t, path[i].Y + sy * (1 - t) + ey * t));
        }
        return result;
    }

    /// <summary>
    /// The path up to where it first enters <paramref name="box"/>, ending on its edge; the whole path when it never
    /// does. A bubble's tail stops at the bubble.
    /// </summary>
    public static List<BalloonPoint> UntilInside(IReadOnlyList<BalloonPoint> path, BalloonRect box)
    {
        static bool Inside(BalloonPoint p, BalloonRect r) => p.X >= r.X && p.X <= r.Right && p.Y >= r.Y && p.Y <= r.Bottom;
        var result = new List<BalloonPoint>();
        for (int i = 0; i < path.Count; i++)
        {
            if (!Inside(path[i], box)) { result.Add(path[i]); continue; }
            if (i == 0) return new() { path[0] };
            // Halve the last step until the edge is found (to a tenth of a unit).
            BalloonPoint outside = path[i - 1], inside = path[i];
            for (int k = 0; k < 20; k++)
            {
                var mid = new BalloonPoint((outside.X + inside.X) / 2, (outside.Y + inside.Y) / 2);
                if (Inside(mid, box)) inside = mid; else outside = mid;
            }
            result.Add(inside);
            return result;
        }
        return result;
    }

    /// <summary>
    /// The outline of a tail along the path: <paramref name="startHalf"/> wide (each side) at the first point, growing to
    /// <paramref name="endHalf"/> at the last. Left side out, right side back, as one closed shape.
    /// </summary>
    public static List<BalloonPoint> Ribbon(IReadOnlyList<BalloonPoint> path, double startHalf, double endHalf)
    {
        var left = new List<BalloonPoint>();
        var right = new List<BalloonPoint>();
        if (path.Count < 2) return left;
        double total = Length(path), along = 0;
        for (int i = 0; i < path.Count; i++)
        {
            if (i > 0) along += Arrows.Length(path[i - 1], path[i]);
            var a = path[Math.Max(0, i - 1)];
            var b = path[Math.Min(path.Count - 1, i + 1)];
            double dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Sqrt(dx * dx + dy * dy);
            if (l == 0) continue;
            double t = total > 0 ? along / total : 0, half = startHalf + (endHalf - startHalf) * t;
            double nx = -dy / l * half, ny = dx / l * half;
            left.Add(new BalloonPoint(path[i].X + nx, path[i].Y + ny));
            right.Add(new BalloonPoint(path[i].X - nx, path[i].Y - ny));
        }
        right.Reverse();
        left.AddRange(right);
        return left;
    }
}

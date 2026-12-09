using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// The circle, the straight line and numbered steps. A circle is dragged corner to corner (Shift: a perfect circle),
/// a line end to end (Shift: the eight straight directions), a step is a click (dragging moves it until let go) and
/// takes the next number. Each is one undo step, in the pen's color and line size.
/// </summary>
public partial class InkWindow
{
    private ShapeStroke? shape; // being drawn, the button still down
    private BalloonPoint shapeStart;

    private static bool IsShapeTool(InkTool t) => t is InkTool.Circle or InkTool.Line or InkTool.Steps;

    private static bool ShiftHeld => Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

    /// <summary>The button went down with the circle, line or steps tool.</summary>
    internal ShapeStroke BeginShape(Point at)
    {
        ShapeStroke.PixelsPerDip = scale;
        shapeStart = new BalloonPoint(at.X, at.Y);
        var kind = tool switch { InkTool.Circle => ShapeKind.Circle, InkTool.Line => ShapeKind.Line, _ => ShapeKind.Step };
        int number = kind == ShapeKind.Step ? Shapes.NextStep(StepNumbers) : 0;
        shape = new ShapeStroke(kind, at, ArrowAttributes(), number);
        current = new List<Stroke> { shape };
        board.Drew(current);
        Ink.Strokes.Add(shape);
        return shape;
    }

    /// <summary>The numbers of the steps on screen.</summary>
    private IEnumerable<int> StepNumbers => Ink.Strokes.OfType<ShapeStroke>().Where(s => s.Kind == ShapeKind.Step).Select(s => s.Number);

    /// <summary>The pointer moved: a circle's corner or a line's end follows, a step moves with it.</summary>
    internal void ShapeTo(Point to, bool snap = false)
    {
        if (shape == null) return;
        var end = new BalloonPoint(to.X, to.Y);
        switch (shape.Kind)
        {
            case ShapeKind.Step: shape.SetEnds(end, end); break;
            case ShapeKind.Line: shape.SetEnd(snap ? Arrows.Snap(shapeStart, end) : end); break;
            default: shape.SetEnd(Shapes.Corner(shapeStart, end, snap)); break;
        }
    }

    /// <summary>The button went up: the shape stays, or leaves nothing when the drag was too short to mean it.</summary>
    internal void EndShape()
    {
        if (shape is not { } done) return;
        shape = null;
        if (!done.IsNothing) return;
        Ink.Strokes.Remove(done);
        if (current != null && current.Contains(done)) board.Forget(current);
    }

    /// <summary>Esc while dragging one out: it is dropped, and the layer stays open.</summary>
    private void CancelShape()
    {
        if (shape is not { } done) return;
        shape = null;
        Ink.Strokes.Remove(done);
        if (current != null) board.Forget(current);
        if (Ink.IsMouseCaptured) Ink.ReleaseMouseCapture();
    }

    // ---------- Path arrow: the line you draw, with a head where it ends ----------

    private PathArrowStroke? pathArrow; // being drawn, the button still down

    internal PathArrowStroke BeginPathArrow(Point at)
    {
        pathArrow = new PathArrowStroke(at, ArrowAttributes());
        current = new List<Stroke> { pathArrow };
        board.Drew(current);
        Ink.Strokes.Add(pathArrow);
        return pathArrow;
    }

    internal void PathArrowTo(Point to)
    {
        if (pathArrow == null) return;
        var last = pathArrow.StylusPoints[^1];
        if (Math.Abs(last.X - to.X) + Math.Abs(last.Y - to.Y) < 2) return;
        pathArrow.StylusPoints.Add(new StylusPoint(to.X, to.Y));
    }

    /// <summary>The button went up: the arrow is smoothed and stays, or leaves nothing when it was too short.</summary>
    internal void EndPathArrow()
    {
        if (pathArrow is not { } done) return;
        pathArrow = null;
        if (!done.IsNothing)
        {
            done.Simplify();
            return;
        }
        Ink.Strokes.Remove(done);
        if (current != null && current.Contains(done)) board.Forget(current);
    }

    private void CancelPathArrow()
    {
        if (pathArrow is not { } done) return;
        pathArrow = null;
        Ink.Strokes.Remove(done);
        if (current != null) board.Forget(current);
        if (Ink.IsMouseCaptured) Ink.ReleaseMouseCapture();
    }

    internal int PathArrowCount => Ink.Strokes.OfType<PathArrowStroke>().Count();

    // ---------- Path bubble: a speech bubble whose tail follows the line you draw ----------

    private List<BalloonPoint>? bubblePath; // the line so far, while a path bubble is dragged out

    /// <summary>The pointer moved while a path bubble is dragged out: the line grows and the tail follows it.</summary>
    private void BubblePathTo(InkBalloon balloon, Point to)
    {
        if (bubblePath == null) return;
        var p = new BalloonPoint(to.X, to.Y);
        if (Arrows.Length(bubblePath[^1], p) >= 2) bubblePath.Add(p);
        balloon.SetPath(Paths.Length(bubblePath) >= Paths.MinLength ? bubblePath : null);
    }

    /// <summary>The button went up on a path bubble: its tail keeps the line (simplified); a click is a plain balloon.</summary>
    private void EndBubblePath(InkBalloon balloon)
    {
        if (bubblePath == null) return;
        var path = bubblePath;
        bubblePath = null;
        balloon.SetPath(Paths.Length(path) >= Paths.MinLength ? Paths.Simplify(path, 1.0) : null);
    }

    // ---------- Hold to snap: a rough pen stroke held still becomes a clean line, circle or arrow ----------

    private System.Windows.Threading.DispatcherTimer? holdTimer;
    private Point holdAnchor;

    /// <summary>The pen moved while drawing: the hold starts again from here once it moved past the still radius.</summary>
    private void WatchHold(Point at)
    {
        if (tool != InkTool.Pen || !manager.Settings.InkHoldToSnap) return;
        if (holdTimer == null)
        {
            holdTimer = new System.Windows.Threading.DispatcherTimer { Interval = Snap.Hold };
            holdTimer.Tick += (_, _) => { holdTimer.Stop(); TrySnap(); };
        }
        if (holdTimer.IsEnabled && (at - holdAnchor).Length < Snap.StillRadius) return;
        holdAnchor = at;
        holdTimer.Stop();
        holdTimer.Start();
    }

    private void StopHold() => holdTimer?.Stop();

    /// <summary>The pen stayed still with the button down: the stroke becomes the shape it looks like, if any.</summary>
    internal bool TrySnap()
    {
        if (stroke == null || current == null || tool != InkTool.Pen || Mouse.LeftButton != MouseButtonState.Pressed && !SnapTesting) return false;
        var points = current.SelectMany((s, i) => s.StylusPoints.Skip(i == 0 ? 0 : 1)).Select(p => new BalloonPoint(p.X, p.Y)).ToList();
        var found = Snap.Recognize(points);
        if (found.Kind == SnapKind.None) return false;
        var pieces = current;
        foreach (var s in pieces) Ink.Strokes.Remove(s);
        board.Forget(pieces);
        stroke = null; // the rest of this drag draws nothing
        Stroke clean;
        var at = new Point(found.A.X, found.A.Y);
        switch (found.Kind)
        {
            case SnapKind.Arrow:
                var a = new ArrowStroke(at, ArrowAttributes());
                a.PointTo(found.B);
                clean = a;
                break;
            default:
                var shapeStroke = new ShapeStroke(found.Kind == SnapKind.Circle ? ShapeKind.Circle : ShapeKind.Line, at, ArrowAttributes());
                shapeStroke.SetEnd(found.B);
                clean = shapeStroke;
                break;
        }
        current = new List<Stroke> { clean };
        board.Drew(current);
        Ink.Strokes.Add(clean);
        string name = found.Kind switch { SnapKind.Circle => "a circle", SnapKind.Arrow => "an arrow", _ => "a line" };
        toolbar.SetStatus($"Snapped to {name} (Ctrl+Z takes it back)");
        Log.Info($"Draw on screen: held stroke snapped to {name}");
        return true;
    }

    /// <summary>For tests in code: snap without a real button held down.</summary>
    internal bool SnapTesting { get; set; }

    internal int ShapeCount(ShapeKind kind) => Ink.Strokes.OfType<ShapeStroke>().Count(s => s.Kind == kind);
}

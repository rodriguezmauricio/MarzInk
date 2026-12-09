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

    internal int ShapeCount(ShapeKind kind) => Ink.Strokes.OfType<ShapeStroke>().Count(s => s.Kind == kind);
}

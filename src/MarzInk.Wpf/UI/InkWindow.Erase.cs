using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// The eraser (E, or its button beside Undo): press and sweep, and every stroke the pointer touches goes whole: a pen
/// line, a marker line, an arrow, a candle line, a circle or line. Made for marking up the screen, where a stroke is one
/// idea and half a stroke means nothing. One sweep (press to release) is one Undo step. Balloons, frames and sticky
/// notes keep their own cross.
/// </summary>
public partial class InkWindow
{
    /// <summary>How far from the pointer a stroke still counts as touched, in WPF units (a fingertip, not a pixel).</summary>
    private const double EraserRadius = 9;

    private List<List<Stroke>>? sweep; // what this press took so far
    private Dictionary<Stroke, DrawingVisual>? shapes; // each stroke as drawn, so a circle is hit on its ring, not its corners
    private Point? lastErase;
    private InkTool beforeEraser = InkTool.Pen;

    /// <summary>The eraser on, or off again back to the tool in use before it (E or the button).</summary>
    public void ToggleEraser()
    {
        // E again goes back to the tool used before it (an arrow stays an arrow); Esc goes to the pen (BackToPen).
        if (tool == InkTool.Eraser) { SetTool(beforeEraser); return; }
        beforeEraser = tool is InkTool.Select or InkTool.Pick ? InkTool.Pen : tool;
        SetTool(InkTool.Eraser);
    }

    private void BeginErase(Point at)
    {
        sweep = new List<List<Stroke>>();
        shapes = new Dictionary<Stroke, DrawingVisual>();
        lastErase = null;
        EraseAt(at);
    }

    /// <summary>Takes every stroke under the pointer, and along the way from the last point, so a quick sweep misses none.</summary>
    private void EraseAt(Point at)
    {
        if (sweep == null) return;
        var from = lastErase ?? at;
        lastErase = at;
        double dist = (at - from).Length;
        int steps = Math.Max(1, (int)Math.Ceiling(dist / EraserRadius));
        for (int i = 1; i <= steps; i++)
        {
            var p = from + (at - from) * ((double)i / steps);
            foreach (var hit in Ink.Strokes.Where(s => Touches(s, p)).ToList()) Erase(hit);
        }
    }

    private bool Touches(Stroke s, Point p)
    {
        var box = s.GetBounds();
        box.Inflate(EraserRadius, EraserRadius);
        if (!box.Contains(p)) return false;
        if (!shapes!.TryGetValue(s, out var visual))
        {
            visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) s.Draw(dc);
            shapes[s] = visual;
        }
        bool touched = false;
        VisualTreeHelper.HitTest(visual, null, r =>
        {
            if (r is GeometryHitTestResult { IntersectionDetail: not IntersectionDetail.Empty and not IntersectionDetail.NotCalculated }) touched = true;
            return touched ? HitTestResultBehavior.Stop : HitTestResultBehavior.Continue;
        }, new GeometryHitTestParameters(new EllipseGeometry(p, EraserRadius, EraserRadius)));
        return touched;
    }

    /// <summary>Takes <paramref name="hit"/> with the rest of its stroke (a long line is drawn as several pieces).</summary>
    private void Erase(Stroke hit)
    {
        var pieces = board.Strokes.LastOrDefault(g => g.Contains(hit)) ?? new List<Stroke> { hit };
        foreach (var s in pieces.Where(Ink.Strokes.Contains).ToList()) Ink.Strokes.Remove(s);
        if (pieces.Contains(stroke!)) stroke = null;
        sweep!.Add(pieces);
        UnpickIfGone();
    }

    private void EndErase()
    {
        if (sweep == null) return;
        if (sweep.Count > 0)
        {
            board.Erased(sweep);
            Log.Info($"Draw on screen: erased {sweep.Count} stroke(s)");
        }
        sweep = null;
        shapes = null;
        lastErase = null;
    }

    /// <summary>
    /// Delete over a drawing takes only that drawing (his pick A, 13 Dec 2026): the picked arrow first, else the frame,
    /// balloon, note or text under the pointer, else the top stroke there (a pen line, arrow, shape, candle line), whole.
    /// One Undo brings it back. Nothing under the pointer: nothing happens and the status says Shift+Delete clears all.
    /// </summary>
    internal void DeleteUnderPointer()
    {
        if (picked != null && RemovePicked()) return;
        var at = Mouse.GetPosition(Ink);
        if (NoteAt(at) is { } note)
        {
            RemoveNote(note);
            Log.Info($"Draw on screen: Delete took a {note.GetType().Name}");
            return;
        }
        sweep = new List<List<Stroke>>();
        shapes = new Dictionary<Stroke, DrawingVisual>();
        var hit = Ink.Strokes.LastOrDefault(s => Touches(s, at)); // the newest is drawn on top
        if (hit != null) Erase(hit);
        EndErase();
        if (hit == null) toolbar.SetStatus("Point at a drawing and press Delete. Shift+Delete clears all");
    }

    /// <summary>The frame, balloon, note or text drawn at <paramref name="at"/> (Ink coordinates), the top one first.</summary>
    private InkNote? NoteAt(Point at)
    {
        InkNote? found = null;
        var p = Ink.TranslatePoint(at, NoteLayer);
        VisualTreeHelper.HitTest(NoteLayer, null, r =>
        {
            for (DependencyObject? d = r.VisualHit; d != null && d != NoteLayer; d = VisualTreeHelper.GetParent(d))
                if (d is InkNote n && !n.IsNothing) { found = n; return HitTestResultBehavior.Stop; }
            return HitTestResultBehavior.Continue;
        }, new PointHitTestParameters(p));
        return found;
    }

    /// <summary>For the self-test: one sweep from <paramref name="from"/> to <paramref name="to"/>, as a press, drag and release would.</summary>
    internal void SweepEraser(Point from, Point to)
    {
        BeginErase(from);
        EraseAt(to);
        EndErase();
    }

    /// <summary>A round cursor the eraser's size, so it is plain what it will touch.</summary>
    private static Cursor? eraserCursor;

    private static Cursor EraserCursor => eraserCursor ??= MakeEraserCursor();

    private static Cursor MakeEraserCursor()
    {
        try
        {
            int size = 32, r = (int)EraserRadius + 1;
            using var bmp = new System.Drawing.Bitmap(size, size);
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                int c = size / 2;
                using var fill = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(70, 245, 239, 225));
                using var dark = new System.Drawing.Pen(System.Drawing.Color.FromArgb(230, 10, 9, 7), 3);
                using var light = new System.Drawing.Pen(System.Drawing.Color.FromArgb(255, 245, 239, 225), 1.5f);
                g.FillEllipse(fill, c - r, c - r, 2 * r, 2 * r);
                g.DrawEllipse(dark, c - r, c - r, 2 * r, 2 * r);
                g.DrawEllipse(light, c - r, c - r, 2 * r, 2 * r);
            }
            var icon = bmp.GetHicon();
            if (!MarzInk.Shell.NativeMethods.GetIconInfo(icon, out var info)) return Cursors.Cross;
            info.fIcon = false;
            info.xHotspot = info.yHotspot = size / 2;
            var cursor = MarzInk.Shell.NativeMethods.CreateIconIndirect(ref info);
            return System.Windows.Interop.CursorInteropHelper.Create(new Microsoft.Win32.SafeHandles.SafeFileHandle(cursor, true));
        }
        catch
        {
            return Cursors.Cross;
        }
    }
}

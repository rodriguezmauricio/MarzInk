using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// Linking drawings (his pick B, 13 Dec 2026): with any drawing tool, resting the pointer on a frame, balloon, sticky
/// note, text or step shows a small dot just outside its nearest edge. Drag the dot onto another of those and a
/// dashed, curved arrow links the two; it follows both when either moves. A link is a stroke (<see cref="LinkStroke"/>):
/// Undo, Delete, the eraser and copies all treat it as one, and it is kept in Recent with the drawing.
/// </summary>
public partial class InkWindow
{
    private const double LinkDotSize = 14;
    private const double StepGrab = 4; // a step counts as under the pointer this far outside its disc

    private Canvas? linkLayer;
    private Ellipse? linkDot;
    private System.Windows.Shapes.Path? linkPreview;
    private object? dotOwner, linkingFrom;
    private BalloonPoint dotAt;

    /// <summary>Called once from the constructor: the dot and the line shown while a link is dragged sit above the notes.</summary>
    private void SetUpLinks()
    {
        linkLayer = new Canvas { IsHitTestVisible = true };
        linkPreview = new System.Windows.Shapes.Path
        {
            Stroke = new SolidColorBrush(Color.FromRgb(0xFF, 0x5B, 0x1F)), StrokeThickness = 2.5, StrokeDashArray = new DoubleCollection { 2.6, 1.8 },
            IsHitTestVisible = false, Visibility = Visibility.Collapsed,
        };
        linkDot = new Ellipse
        {
            Width = LinkDotSize, Height = LinkDotSize, Fill = new SolidColorBrush(Color.FromRgb(0xF5, 0xEF, 0xE1)),
            Stroke = new SolidColorBrush(Color.FromRgb(0xFF, 0x5B, 0x1F)), StrokeThickness = 2.5, Cursor = Cursors.Cross,
            Visibility = Visibility.Collapsed, ToolTip = "Drag onto another drawing to link them",
        };
        linkDot.MouseLeftButtonDown += LinkDot_Down;
        linkDot.MouseMove += LinkDot_Move;
        linkDot.MouseLeftButtonUp += LinkDot_Up;
        linkDot.LostMouseCapture += (_, _) => EndLinkDrag(null);
        linkLayer.Children.Add(linkPreview);
        linkLayer.Children.Add(linkDot);
        LinkHost.Children.Add(linkLayer);
        PreviewMouseMove += (_, e) => { if (linkingFrom == null) UpdateLinkDot(e.GetPosition(Ink)); };
        MouseLeave += (_, _) => { if (linkingFrom == null) HideLinkDot(); };
    }

    /// <summary>The box of a link end on the layer now, or null when it is not there (deleted, undone, empty).</summary>
    private BalloonRect? LinkBox(object end)
    {
        switch (end)
        {
            case InkNote note when board.Balloons.Contains(note) && !note.IsNothing:
                return note switch
                {
                    InkFrame f => f.Area,
                    InkBalloon b => b.Body,
                    InkSticky s => s.Body,
                    InkLabel l => l.Area,
                    _ => null,
                };
            case ShapeStroke { Kind: ShapeKind.Step } step when Ink.Strokes.Contains(step):
                double d = Shapes.StepDiameter(step.DrawingAttributes.Width);
                return new BalloonRect(step.From.X - d / 2, step.From.Y - d / 2, d, d);
            default:
                return null;
        }
    }

    /// <summary>The drawing a link can start or end on at <paramref name="at"/>: a note on top, else a step.</summary>
    private object? LinkTargetAt(Point at)
    {
        if (NoteAt(at) is { } note && LinkBox(note) != null) return note;
        foreach (var step in Ink.Strokes.OfType<ShapeStroke>().Where(s => s.Kind == ShapeKind.Step).Reverse())
        {
            double r = Shapes.StepDiameter(step.DrawingAttributes.Width) / 2 + StepGrab;
            if ((at - new Point(step.From.X, step.From.Y)).Length <= r) return step;
        }
        return null;
    }

    private bool LinksAllowed =>
        !snipping && !PassThrough && !IsPutAway && !drawingsLocked && typing == null && placing == null && !Ink.IsMouseCaptured &&
        tool is not (InkTool.Select or InkTool.Pick or InkTool.Eraser) && Mouse.LeftButton != MouseButtonState.Pressed;

    private void UpdateLinkDot(Point at)
    {
        if (linkDot == null) return;
        if (!LinksAllowed) { HideLinkDot(); return; }
        // Near the dot already: it stays put, so the pointer can reach it.
        if (dotOwner != null && (at - new Point(dotAt.X, dotAt.Y)).Length <= LinkDotSize) return;
        var target = LinkTargetAt(at);
        if (target == null || LinkBox(target) is not { } box)
        {
            // Just left a drawing toward its dot: keep it a moment longer.
            if (dotOwner != null && LinkBox(dotOwner) is { } owned && Near(owned, at, Links.DotOut + LinkDotSize)) return;
            HideLinkDot();
            return;
        }
        dotOwner = target;
        dotAt = Links.Dot(box, new BalloonPoint(at.X, at.Y));
        Canvas.SetLeft(linkDot, dotAt.X - LinkDotSize / 2);
        Canvas.SetTop(linkDot, dotAt.Y - LinkDotSize / 2);
        linkDot.Visibility = Visibility.Visible;
    }

    private static bool Near(BalloonRect r, Point p, double by) =>
        p.X >= r.X - by && p.X <= r.Right + by && p.Y >= r.Y - by && p.Y <= r.Bottom + by;

    private void HideLinkDot()
    {
        dotOwner = null;
        if (linkDot != null) linkDot.Visibility = Visibility.Collapsed;
    }

    private void LinkDot_Down(object sender, MouseButtonEventArgs e)
    {
        if (dotOwner == null) return;
        e.Handled = true;
        EndTyping();
        linkingFrom = dotOwner;
        linkDot!.CaptureMouse();
        toolbar.FadeWhileDrawing(true);
        DrawLinkPreview(e.GetPosition(Ink));
    }

    private void LinkDot_Move(object sender, MouseEventArgs e)
    {
        if (linkingFrom == null) return;
        var at = e.GetPosition(Ink);
        DrawLinkPreview(at);
        Canvas.SetLeft(linkDot, at.X - LinkDotSize / 2);
        Canvas.SetTop(linkDot, at.Y - LinkDotSize / 2);
    }

    private void LinkDot_Up(object sender, MouseButtonEventArgs e)
    {
        if (linkingFrom == null) return;
        e.Handled = true;
        var target = LinkTargetAt(e.GetPosition(Ink));
        EndLinkDrag(target);
    }

    private void DrawLinkPreview(Point at)
    {
        if (linkingFrom == null || LinkBox(linkingFrom) is not { } from || linkPreview == null) return;
        var target = LinkTargetAt(at);
        BalloonPoint start, end;
        if (target != null && target != linkingFrom && LinkBox(target) is { } to && Links.Ends(from, to) is { } both)
            (start, end) = both;
        else
        {
            end = new BalloonPoint(at.X, at.Y);
            start = Links.Exit(from, end);
        }
        var (c1, c2) = Links.Curve(start, end);
        var figure = new PathFigure { StartPoint = new Point(start.X, start.Y) };
        figure.Segments.Add(new BezierSegment(new Point(c1.X, c1.Y), new Point(c2.X, c2.Y), new Point(end.X, end.Y), true));
        linkPreview.Data = new PathGeometry(new[] { figure });
        linkPreview.Stroke = new SolidColorBrush(Ink.DefaultDrawingAttributes.Color);
        linkPreview.Visibility = Visibility.Visible;
    }

    /// <summary>The drag ended: a link to <paramref name="target"/> when it is another drawing with room between them.</summary>
    private void EndLinkDrag(object? target)
    {
        if (linkingFrom is not { } from) return;
        linkingFrom = null;
        if (linkDot!.IsMouseCaptured) linkDot.ReleaseMouseCapture();
        linkPreview!.Visibility = Visibility.Collapsed;
        toolbar.FadeWhileDrawing(false);
        HideLinkDot();
        if (target == null || target == from) return;
        if (LinkBox(from) is not { } a || LinkBox(target) is not { } b || Links.Ends(a, b) == null)
        {
            toolbar.SetStatus("Too close to link: move them apart first");
            return;
        }
        var link = AddLink(from, target, Ink.DefaultDrawingAttributes.Color, 2.5);
        board.Drew(new List<Stroke> { link });
        Log.Info($"Draw on screen: linked a {Kind(from)} to a {Kind(target)}");
    }

    private static string Kind(object end) => end is ShapeStroke ? "step" : end.GetType().Name.Replace("Ink", "").ToLowerInvariant();

    private LinkStroke AddLink(object from, object to, Color color, double width)
    {
        var link = new LinkStroke(from, to, LinkBox, new DrawingAttributes { Color = color, Width = width, Height = width, FitToCurve = false });
        Ink.Strokes.Add(link);
        return link;
    }

    /// <summary>Something moved, went or came back: every link follows its ends.</summary>
    private void RefreshLinks(object? only = null)
    {
        foreach (var link in Ink.Strokes.OfType<LinkStroke>().ToList())
            if (only == null || link.From == only || link.To == only) link.Follow();
    }

    // ---------- Kept in Recent ----------

    /// <summary>The links as data, by the ends' places in the copy's note and shape lists; links with an end not kept are left out.</summary>
    private static void SaveLinks(SessionData session, IEnumerable<LinkStroke> links, IReadOnlyDictionary<object, LinkEnd> ends)
    {
        foreach (var l in links)
            if (ends.TryGetValue(l.From, out var a) && ends.TryGetValue(l.To, out var b))
                session.Links.Add(new LinkData(a, b, l.DrawingAttributes.Color.ToString(), l.DrawingAttributes.Width));
    }

    private void RestoreLinks(SessionData session, IReadOnlyList<InkNote?> notes, IReadOnlyList<ShapeStroke> shapes, List<Stroke> restored)
    {
        object? End(LinkEnd e) => e.Kind switch
        {
            LinkEnd.Note when e.Index >= 0 && e.Index < notes.Count => notes[e.Index],
            LinkEnd.Shape when e.Index >= 0 && e.Index < shapes.Count => shapes[e.Index],
            _ => null,
        };
        foreach (var l in session.Links ?? new())
        {
            if (End(l.From) is not { } from || End(l.To) is not { } to) continue;
            var color = ColorConverter.ConvertFromString(l.Color) is Color k ? k : Colors.Orange;
            restored.Add(AddLink(from, to, color, l.Width));
        }
    }
}

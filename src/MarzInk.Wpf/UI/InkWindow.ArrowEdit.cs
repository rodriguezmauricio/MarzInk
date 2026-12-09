using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// Arrows stay editable after they are drawn. With the arrow tool on, press on an arrow: its line moves the whole
/// arrow, an end moves that end (Shift keeps it straight). The arrow pressed stays picked, with a dot on each end:
/// a color (Shift+1 to 5 or a dot under the bar) or a line size then goes to it, Backspace removes it, Esc or another
/// tool lets go. Like moving a frame, an edit is not an undo step of its own. The dots are never in a copy.
/// </summary>
public partial class InkWindow
{
    private ArrowStroke? picked;
    private ArrowPart editPart;
    private Point editFrom;
    private BalloonPoint editStartFrom, editStartTo;
    private bool editing;
    private Ellipse? tailDot, headDot;

    /// <summary>The topmost arrow under <paramref name="at"/> and the part of it there, or null.</summary>
    private (ArrowStroke Arrow, ArrowPart Part)? ArrowAt(Point at)
    {
        var p = new BalloonPoint(at.X, at.Y);
        foreach (var a in Ink.Strokes.OfType<ArrowStroke>().Reverse())
            if (Arrows.HitPart(a.From, a.To, p, a.DrawingAttributes.Width) is var part and not ArrowPart.None) return (a, part);
        return null;
    }

    /// <summary>The button went down with the arrow tool: on an arrow, that arrow is picked and the drag edits it.</summary>
    internal bool TryGrabArrow(Point at)
    {
        if (ArrowAt(at) is not { } hit) return false;
        Pick(hit.Arrow);
        editPart = hit.Part;
        editFrom = at;
        editStartFrom = hit.Arrow.From;
        editStartTo = hit.Arrow.To;
        editing = true;
        return true;
    }

    /// <summary>The pointer moved while an arrow is held: its line or end follows.</summary>
    internal void DragArrowTo(Point at, bool snap = false)
    {
        if (!editing || picked == null) return;
        var (from, to) = Arrows.Drag(editPart, editStartFrom, editStartTo, at.X - editFrom.X, at.Y - editFrom.Y, snap);
        if (!Arrows.IsBigEnough(from, to)) return; // an end dragged onto the other would leave no arrow
        picked.SetEnds(from, to);
        PlaceArrowDots();
    }

    private void EndArrowEdit()
    {
        editing = false;
        EndArrowCopy();
    }

    /// <summary>With the arrow tool and no button down: the pointer shows what a press on an arrow would do.</summary>
    private void HoverArrows(Point at)
    {
        if (tool != InkTool.Arrow) return;
        if (drawingsLocked) { Ink.Cursor = Cursors.Cross; return; }
        Ink.Cursor = ArrowAt(at)?.Part switch
        {
            ArrowPart.Body => Cursors.SizeAll,
            ArrowPart.Head or ArrowPart.Tail => Cursors.Hand,
            _ => Cursors.Cross,
        };
    }

    private void Pick(ArrowStroke arrow)
    {
        picked = arrow;
        if (tailDot == null)
        {
            tailDot = Dot();
            headDot = Dot();
            StripLayer.Children.Add(tailDot);
            StripLayer.Children.Add(headDot);
        }
        tailDot.Visibility = headDot!.Visibility = Visibility.Visible;
        PlaceArrowDots();
    }

    /// <summary>Lets go of the picked arrow (another tool, Esc, a new arrow, or it is gone).</summary>
    internal void Unpick()
    {
        picked = null;
        editing = false;
        if (tailDot != null) tailDot.Visibility = headDot!.Visibility = Visibility.Collapsed;
    }

    /// <summary>After Undo or Clear: a picked arrow that is no longer on the layer is let go.</summary>
    private void UnpickIfGone()
    {
        if (picked != null && !Ink.Strokes.Contains(picked)) Unpick();
        EndAdjustIfGone();
    }

    private static Ellipse Dot() => new()
    {
        Width = 11, Height = 11, Fill = Theme.Cream, Stroke = new SolidColorBrush(Color.FromRgb(0x19, 0x1B, 0x1D)), StrokeThickness = 2,
        IsHitTestVisible = false, Visibility = Visibility.Collapsed,
    };

    private void PlaceArrowDots()
    {
        if (picked == null || tailDot == null || headDot == null) return;
        Canvas.SetLeft(tailDot, picked.From.X - tailDot.Width / 2);
        Canvas.SetTop(tailDot, picked.From.Y - tailDot.Height / 2);
        Canvas.SetLeft(headDot, picked.To.X - headDot.Width / 2);
        Canvas.SetTop(headDot, picked.To.Y - headDot.Height / 2);
    }

    /// <summary>A color chosen while an arrow is picked paints that arrow too.</summary>
    private void RecolorPicked(int index)
    {
        if (picked == null) return;
        var attributes = picked.DrawingAttributes.Clone();
        attributes.Color = (Color)ColorConverter.ConvertFromString(ScreenInk.Colors[index]);
        picked.DrawingAttributes = attributes;
    }

    /// <summary>A line size chosen while an arrow is picked goes to that arrow too.</summary>
    private void ResizePicked()
    {
        if (picked == null) return;
        var attributes = picked.DrawingAttributes.Clone();
        attributes.Width = attributes.Height = ScreenInk.PenWidthAt(penSize);
        picked.DrawingAttributes = attributes;
    }

    /// <summary>Backspace: the picked arrow goes.</summary>
    private bool RemovePicked()
    {
        if (picked is not { } arrow) return false;
        Ink.Strokes.Remove(arrow);
        Unpick();
        return true;
    }

    internal ArrowStroke? PickedArrow => picked;
}

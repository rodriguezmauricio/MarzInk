using System.Windows;
using System.Windows.Ink;
using System.Windows.Media;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// Draw on screen's speech balloons and frames ("notes"): placing, typing, removing, and the Undo they share with the
/// strokes.
/// </summary>
public partial class InkWindow
{
    /// <summary>The notes, which share one numbering, and one history for strokes (each a list of pieces) and notes.</summary>
    private readonly InkBoard<List<Stroke>, InkNote> board = new();
    private InkNote? typing, placing; // being typed in; being dragged out with the button still down
    private NotePicture? ghostNotes;

    public bool IsTyping => typing != null;
    internal IReadOnlyList<InkNote> NoteList => board.Balloons;

    /// <summary>The monitor in WPF units.</summary>
    private Size LayerSize => new(screen.Width / scale, screen.Height / scale);

    /// <summary>A new, empty balloon pointing at <paramref name="tip"/>, for the pointer now at <paramref name="release"/>.</summary>
    internal InkBalloon AddBalloon(Point tip, Point release) =>
        Add(new InkBalloon(new BalloonPoint(tip.X, tip.Y), () => LayerSize, scale), release);

    /// <summary>A new frame with one corner at <paramref name="anchor"/>; <see cref="InkNote.PlaceAt"/> drags the other.</summary>
    internal InkFrame AddFrame(Point anchor) =>
        Add(new InkFrame(new BalloonPoint(anchor.X, anchor.Y), () => LayerSize, scale) { Place = textPlace }, anchor);

    /// <summary>A new, empty sticky note centered on <paramref name="at"/>, in the paper of the current color.</summary>
    internal InkSticky AddSticky(Point at) => Add(new InkSticky(color, () => LayerSize, scale), at);

    private T Add<T>(T note, Point pointer) where T : InkNote
    {
        note.Pressed += pressed => { if (typing != pressed) EndTyping(); };
        note.EditRequested += EditNote;
        note.RemoveRequested += RemoveNote;
        note.DuplicateRequested += DuplicateNote;
        note.CopyNotMoved += DropUnmovedCopy;
        note.Moved += moved =>
        {
            if (moved == typing) UpdateStrip();
            RefreshLinks(moved);
            MarkChanged();
        };
        note.SetTextColor(InkText.Tones[textTone]);
        note.PlaceAt(new BalloonPoint(pointer.X, pointer.Y));
        board.Add(note);
        NoteLayer.Children.Add(note);
        Renumber();
        MarkChanged();
        return note;
    }

    /// <summary>The button went down with the balloon or frame tool: a new one starts at <paramref name="at"/>.</summary>
    internal InkNote BeginPlacing(Point at)
    {
        bubblePath = tool == InkTool.PathBubble ? new List<BalloonPoint> { new(at.X, at.Y) } : null;
        return placing = tool switch
        {
            InkTool.Frame => AddFrame(at),
            InkTool.Note => AddSticky(at),
            InkTool.Text => AddLabel(at),
            _ => AddBalloon(at, at),
        };
    }

    /// <summary>A new, empty text at <paramref name="at"/> in the current pen color and the last look; a drag makes it a box.</summary>
    internal InkLabel AddLabel(Point at)
    {
        var label = new InkLabel(new BalloonPoint(at.X, at.Y), color, () => LayerSize, scale);
        label.SetLook(textLook);
        return Add(label, at);
    }

    /// <summary>The pointer moved with the button still down.</summary>
    internal void PlaceTo(Point at)
    {
        placing?.PlaceAt(new BalloonPoint(at.X, at.Y));
        if (placing is InkBalloon balloon) BubblePathTo(balloon, at);
    }

    /// <summary>Puts the cursor in a balloon or a frame's caption.</summary>
    internal void EditNote(InkNote note)
    {
        if (typing != note) EndTyping();
        typing = note;
        if (note is InkLabel label) textLook = label.Look; // its strip shows its own look
        if (interactive && !IsActive) Activate();
        note.BeginEdit(takeKeyboard: interactive);
        RefreshTools();
    }

    /// <summary>
    /// Leaves the text box. A balloon with nothing in it goes; a frame stays as a plain frame. False when nobody was
    /// typing.
    /// </summary>
    internal bool EndTyping()
    {
        if (typing is not { } note) return false;
        typing = null;
        // The keyboard leaves the box first, so an input method hands over what it was still composing.
        if (interactive && IsVisible) Ink.Focus();
        note.EndEdit();
        if (note.IsNothing) Discard(note);
        MarkChanged();
        RefreshTools();
        return true;
    }

    /// <summary>Before anything else happens to the layer: nothing half-placed, no open text box.</summary>
    private void FinishNotes()
    {
        EndArrow();
        CancelPlacing();
        EndTyping();
    }

    internal void RemoveNote(InkNote note)
    {
        if (typing == note)
        {
            typing = null;
            if (interactive) Ink.Focus();
            note.EndEdit();
        }
        if (note.IsNothing) Discard(note);
        else
        {
            board.Remove(note); // Undo brings it back
            NoteLayer.Children.Remove(note);
            Renumber();
            MarkChanged();
        }
        RefreshLinks(note);
        RefreshTools();
    }

    private void Discard(InkNote note)
    {
        board.Discard(note);
        NoteLayer.Children.Remove(note);
        RefreshLinks(note);
        Renumber();
        MarkChanged();
    }

    private void Renumber()
    {
        int n = 0;
        foreach (var note in board.Balloons) note.Number = note.Numbered ? ++n : 0; // texts take no number
        ghostNotes?.InvalidateVisual();
    }

    /// <summary>
    /// The button went up (or the mouse was taken away): the balloon or frame stays and takes the typing. A frame drag
    /// too small to mean anything leaves nothing.
    /// </summary>
    internal void FinishPlacing()
    {
        if (placing is not { } note) return;
        placing = null;
        if (note is InkBalloon balloon) EndBubblePath(balloon);
        if (note is InkFrame && note.IsNothing) Discard(note);
        else EditNote(note);
    }

    private void CancelPlacing()
    {
        if (placing is not { } note) return;
        placing = null;
        bubblePath = null;
        Discard(note);
        if (Ink.IsMouseCaptured) Ink.ReleaseMouseCapture();
    }

    /// <summary>Closing takes the mouse away: something still being dragged out must not try to take the typing.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        CancelPlacing();
        base.OnClosing(e);
        if (e.Cancel) return;
        autosaveTimer?.Stop();
        // Off the screen first: the last draft (a picture of a frozen screen can take a moment to write) is saved with
        // nothing left showing, so closing looks instant.
        toolbar.Hide();
        ghost?.Hide();
        if (IsVisible) Hide();
        FlushAutosave();
    }

    /// <summary>The balloons and frames as a still picture, for the click-through copy shown during Use apps.</summary>
    private sealed class NotePicture(IReadOnlyList<InkNote> notes) : FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            foreach (var note in notes) note.Draw(dc);
        }
    }
}

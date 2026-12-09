using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using MarzInk.Core;

namespace MarzInk.UI;

/// <summary>
/// Two ways to stop a press from doing the wrong thing on a drawing already there.
/// Lock (L, or the padlock on the bar): frames, bubbles, notes, texts and arrows stop taking the mouse, so a press
/// always starts something new, even right on a frame's line or an arrow. L again (or the padlock) edits them again.
/// Lasts until the layer closes. Holding Shift does the same for one press, as before.
/// Alt+drag: a copy of the frame, bubble, note, text or arrow pressed, moved by the drag. One Undo takes the copy back;
/// an Alt+click that never moves leaves no copy.
/// </summary>
public partial class InkWindow
{
    private bool drawingsLocked, shiftOver;
    private ArrowStroke? freshArrowCopy;
    private List<Stroke>? freshArrowStep;
    private BalloonPoint freshArrowFrom;

    /// <summary>On: every press draws something new; nothing already drawn can be grabbed.</summary>
    public bool DrawingsLocked => drawingsLocked;

    public void ToggleLock() => SetLocked(!drawingsLocked);

    internal void SetLocked(bool on)
    {
        drawingsLocked = on;
        if (on)
        {
            EndTyping();
            Unpick();
            if (tool == InkTool.Arrow) Ink.Cursor = Cursors.Cross;
        }
        UpdateNoteHits();
        toolbar.Refresh();
        toolbar.SetStatus(on ? $"Drawings locked: every press draws ({KeyOf(InkAction.Lock)} to edit them again)" : "Drawings can be moved and edited again");
        Log.Info($"Draw on screen: drawings {(on ? "locked" : "unlocked")}");
    }

    /// <summary>The notes take the mouse unless the drawings are locked or Shift is held.</summary>
    private void UpdateNoteHits() => NoteLayer.IsHitTestVisible = !drawingsLocked && !shiftOver;

    /// <summary>Alt is down (asked of Windows too: the layer may not have the keyboard).</summary>
    private static bool AltHeld => Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) || Down(0x12);

    // ---------- Alt+drag: copy a note ----------

    private void DuplicateNote(InkNote original, MouseButtonEventArgs e)
    {
        EndTyping();
        if (DataOf(original) is not { } data || RestoreNote(data, 1, 1) is not { } copy)
        {
            Log.Warn($"Draw on screen: could not copy a {original.GetType().Name}");
            return;
        }
        Renumber();
        NoteLayer.UpdateLayout(); // a brand-new note can only take the mouse once it is laid out
        if (!copy.DragFrom(e))
        {
            Discard(copy);
            Log.Warn("Draw on screen: the copy could not take the mouse");
            return;
        }
        toolbar.SetStatus("Copy: drag it where it goes (Ctrl+Z takes it back)");
        RefreshTools();
    }

    private void DropUnmovedCopy(InkNote copy)
    {
        Discard(copy);
        toolbar.SetStatus("No copy: drag with Alt held to make one");
        RefreshTools();
    }

    // ---------- Alt+drag: copy an arrow ----------

    /// <summary>With the arrow tool and Alt held on an arrow: a copy is made and the drag moves the whole copy.</summary>
    internal bool TryCopyArrow(Point at)
    {
        if (ArrowAt(at) is not { } hit) return false;
        var source = hit.Arrow;
        var copy = new ArrowStroke(new Point(source.From.X, source.From.Y), source.DrawingAttributes.Clone());
        copy.PointTo(source.To);
        Ink.Strokes.Add(copy);
        var step = new List<Stroke> { copy };
        board.Drew(step); // one Undo takes the copy back
        freshArrowCopy = copy;
        freshArrowStep = step;
        freshArrowFrom = copy.From;
        Pick(copy);
        editPart = ArrowPart.Body; // a copy always moves whole, wherever it was pressed
        editFrom = at;
        editStartFrom = copy.From;
        editStartTo = copy.To;
        editing = true;
        toolbar.SetStatus("Copy: drag it where it goes (Ctrl+Z takes it back)");
        return true;
    }

    /// <summary>The drag of an arrow copy ended: a copy that never moved would sit unseen on the first, so it goes.</summary>
    private void EndArrowCopy()
    {
        if (freshArrowCopy is not { } copy) return;
        var step = freshArrowStep;
        freshArrowCopy = null;
        freshArrowStep = null;
        if (copy.From != freshArrowFrom) return;
        Ink.Strokes.Remove(copy);
        if (step != null) board.Forget(step);
        UnpickIfGone();
        toolbar.SetStatus("No copy: drag with Alt held to make one");
    }
}

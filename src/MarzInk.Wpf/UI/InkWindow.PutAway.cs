using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using MarzInk.Core;
using MarzInk.Shell;

namespace MarzInk.UI;

/// <summary>
/// Esc puts the drawing away instead of closing it (his pick A, 11 Dec 2026): the layer, the bar and the Use apps copy
/// all hide, nothing stays on screen to catch a click, and the shortcut brings the drawing back as it was. Shift+Esc
/// (or the bar's cross) closes for real; the draft is in Recent either way. An empty layer just closes. After
/// <see cref="EscKey.PutAwayFor"/> put away, the layer closes by itself to free its memory.
/// While the drawing shows, Esc is the pen's even when the keyboard is on an app behind it (<see cref="EscGuard"/>),
/// and a frame around the whole screen says the pen is up (his ask, 13 Dec 2026).
/// </summary>
public partial class InkWindow
{
    private EscGuard? escGuard;
    private DispatcherTimer? putAwayTimer;

    /// <summary>The drawing is kept but nothing of it is on screen; the shortcut brings it back.</summary>
    public bool IsPutAway { get; private set; }

    /// <summary>Put away (true) or brought back (false): a host can treat a put-away pen as closed meanwhile.</summary>
    public event Action<bool>? PutAwayChanged;

    private void GuardEsc(bool on)
    {
        if (on && !interactive) return; // self-tests open the layer without the keyboard: leave Esc alone
        escGuard ??= new EscGuard(h => h == Handle, IsPenDialog, EscFromOutside);
        escGuard.Sync(on);
    }

    /// <summary>The pen's own dialogs keep their Esc (it closes them).</summary>
    private static bool IsPenDialog(IntPtr hwnd) => HwndSource.FromHwnd(hwnd)?.RootVisual is HelpWindow or InkSettingsWindow;

    /// <summary>Esc pressed while the keyboard was on another window: the same as Esc on the layer.</summary>
    private void EscFromOutside(bool shift)
    {
        if (done || IsPutAway) return;
        Log.Info($"Draw on screen: {(shift ? "Shift+Esc" : "Esc")} kept from the window behind");
        if (PassThrough)
        {
            if (shift) Close();
            else SetPassThrough(false);
            return;
        }
        PressKey(Key.Escape, shift ? ModifierKeys.Shift : ModifierKeys.None);
    }

    /// <summary>Hides the drawing, keeps it, and frees Esc and the screen. Nothing drawn: closes instead.</summary>
    internal void PutAway()
    {
        if (done || IsPutAway) return;
        if (snipping || !HasDrawing) { Close(); return; }
        FinishNotes();
        CancelDrag();
        HideLoupe();
        CancelPickFor();
        StopCtrlWatch();
        if (PassThrough)
        {
            ghost?.Close();
            ghost = null;
            ghostNotes = null;
            PassThrough = false;
        }
        IsPutAway = true;
        GuardEsc(false);
        toolbar.Hide();
        Hide();
        FlushAutosave();
        putAwayTimer?.Stop();
        putAwayTimer = new DispatcherTimer { Interval = EscKey.PutAwayFor };
        putAwayTimer.Tick += (_, _) =>
        {
            putAwayTimer?.Stop();
            Log.Info("Draw on screen: put away for 30 minutes, closing (the drawing is in Recent)");
            Close();
        };
        putAwayTimer.Start();
        PutAwayChanged?.Invoke(true);
        Log.Info($"Draw on screen: put away with {Ink.Strokes.Count} stroke(s) and {board.Balloons.Count} note(s)");
    }

    /// <summary>The shortcut on a put-away drawing: back on its screen exactly as it was, with the keyboard.</summary>
    internal void BringBack()
    {
        if (!IsPutAway || done) return;
        putAwayTimer?.Stop();
        putAwayTimer = null;
        IsPutAway = false;
        PutAwayChanged?.Invoke(false);
        Show();
        // Same exact pixels as before (WPF may rescale a window shown again on a monitor with another DPI).
        NativeMethods.SetWindowPos(Handle, IntPtr.Zero, screen.X, screen.Y, screen.Width, screen.Height, NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
        toolbar.ShowOn(screen, scale);
        if (interactive) TakeForeground();
        GuardEsc(true);
        UpdateFrame();
        toolbar.Refresh();
        toolbar.SetStatus("Your drawing is back. Esc puts it away, Shift+Esc closes");
        Log.Info("Draw on screen: brought back from put away");
    }

    /// <summary>The frame around the whole screen: up whenever the layer is, except over a snip or a selection being dragged.</summary>
    private void UpdateFrame() =>
        ScreenFrame.Visibility = snipping || dragStart != null ? Visibility.Collapsed : Visibility.Visible;

    private void StopPutAway()
    {
        putAwayTimer?.Stop();
        putAwayTimer = null;
        escGuard?.Dispose();
    }
}

using System.Diagnostics;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using MarzInk.Core;
using static MarzInk.Shell.NativeMethods;

namespace MarzInk.UI;

/// <summary>
/// The live layer and the apps under it. Three things let the apps go on while the layer is open:
/// the layer doesn't count as covering them (so browsers and videos keep playing), the mouse wheel goes to the app
/// under the pointer, and holding Ctrl alone sends clicks to the apps until it is let go (Use apps, for a moment).
/// </summary>
public partial class InkWindow
{
    /// <summary>How long Ctrl must be held alone before clicks go to the apps: shorter than this is Ctrl+Z, Ctrl+C...</summary>
    private const int CtrlHoldMs = 250;

    private DispatcherTimer? ctrlWatch;
    private long ctrlSince;
    private bool ctrlSpoiled, ctrlPeek;

    /// <summary>
    /// Chromium apps (Chrome, Edge, Spotify, Discord, VS Code) and Firefox stop drawing a window they think is fully
    /// covered, so under a full-screen layer a video looked frozen and only moved for a moment after a click. They
    /// don't count tool windows as covering anything (Chromium's hwnd_util tests: "Tool windows are not considered
    /// visible and opaque"). A tool window also stays out of Alt+Tab, which suits the layer.
    /// </summary>
    private void LetAppsUnderneathDraw()
    {
        long ex = GetWindowLongPtr(Handle, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(Handle, GWL_EXSTYLE, new IntPtr(ex | WS_EX_TOOLWINDOW));
    }

    // ---------- Ctrl held: clicks go to the apps ----------

    /// <summary>Every key down on the layer passes here first. Ctrl alone starts the watch; any other key spoils it.</summary>
    private void WatchCtrl(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is not (Key.LeftCtrl or Key.RightCtrl))
        {
            ctrlSpoiled = true; // Ctrl+Z, Ctrl+C and friends: a shortcut, not a hold
            return;
        }
        if (e.IsRepeat || ctrlWatch != null || PassThrough || IsFrozen || IsTyping || !interactive) return;
        ctrlSince = Stopwatch.GetTimestamp();
        ctrlSpoiled = false;
        ctrlWatch = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) };
        ctrlWatch.Tick += (_, _) => CtrlTick();
        ctrlWatch.Start();
    }

    private static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    private void CtrlTick()
    {
        bool held = Down(VK_CONTROL);
        if (!ctrlPeek)
        {
            if (!held || ctrlSpoiled || IsFrozen || IsTyping || done) { StopCtrlWatch(); return; }
            if (Stopwatch.GetElapsedTime(ctrlSince).TotalMilliseconds < CtrlHoldMs) return;
            // A drag in progress (a stroke, a frame) keeps the layer: Ctrl then is only a modifier.
            if (Down(VK_LBUTTON) || Down(VK_RBUTTON) || Down(VK_MBUTTON) || stroke != null || placing != null || arrow != null || dragStart != null)
            {
                StopCtrlWatch();
                return;
            }
            ctrlPeek = true;
            SetPassThrough(true);
            toolbar.SetStatus("Clicks go to the apps while Ctrl is held");
            Log.Info("Draw on screen: Ctrl held, clicks go to the apps");
            return;
        }
        // Use apps was ended some other way (the shortcut, the bar): nothing left to undo.
        if (!PassThrough) { StopCtrlWatch(); return; }
        if (held) return;
        StopCtrlWatch();
        SetPassThrough(false);
        Log.Info("Draw on screen: Ctrl let go, back to drawing");
    }

    private void StopCtrlWatch()
    {
        ctrlWatch?.Stop();
        ctrlWatch = null;
        ctrlPeek = false;
    }

    // ---------- The mouse wheel goes to the app under the pointer ----------

    /// <summary>
    /// Live, the wheel scrolls the app under the pointer, as if the layer weren't there. Frozen, the screen is a
    /// picture, so there is nothing to scroll.
    /// </summary>
    private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (IsFrozen || IsTyping) return;
        e.Handled = true;
        GetCursorPos(out var at);
        var target = AppUnder(at);
        if (target == IntPtr.Zero) return;
        // WM_MOUSEWHEEL: delta in the high word, mouse buttons and keys in the low word, the pointer in screen pixels.
        int keys = (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) ? 0x08 : 0) | (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 0x04 : 0);
        var wParam = new IntPtr((e.Delta << 16) | keys);
        var lParam = new IntPtr((at.Y << 16) | (at.X & 0xFFFF));
        PostMessage(target, WM_MOUSEWHEEL, wParam, lParam);
    }

    /// <summary>
    /// The window the pointer would be over without MarzInk: the first visible top-level window below the layer
    /// that holds the point (skipping MarzInk's own bar and ink, hidden virtual desktops and click-through
    /// overlays), then its deepest child there.
    /// </summary>
    private IntPtr AppUnder(POINT at)
    {
        uint self = (uint)Environment.ProcessId;
        for (var w = GetWindowRelative(Handle, GW_HWNDNEXT); w != IntPtr.Zero; w = GetWindowRelative(w, GW_HWNDNEXT))
        {
            if (!IsWindowVisible(w)) continue;
            GetWindowThreadProcessId(w, out uint pid);
            if (pid == self) continue;
            if ((GetWindowLongPtr(w, GWL_EXSTYLE).ToInt64() & WS_EX_TRANSPARENT) != 0) continue;
            if (DwmGetWindowAttribute(w, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) continue;
            if (!GetWindowRect(w, out var r) || at.X < r.Left || at.X >= r.Right || at.Y < r.Top || at.Y >= r.Bottom) continue;
            var deepest = w;
            for (int depth = 0; depth < 32; depth++)
            {
                var p = at;
                ScreenToClient(deepest, ref p);
                var child = ChildWindowFromPointEx(deepest, p, CWP_SKIPINVISIBLE | CWP_SKIPDISABLED | CWP_SKIPTRANSPARENT);
                if (child == IntPtr.Zero || child == deepest) break;
                deepest = child;
            }
            return deepest;
        }
        return IntPtr.Zero;
    }

    // ---------- Shift held: draw over frames, balloons and notes ----------

    private bool arrowOverNotes;

    /// <summary>
    /// Holding Shift lets a press start a stroke, an arrow or a new frame right on top of a frame's line, a balloon or a
    /// note, instead of grabbing it: the notes stop taking the mouse until Shift is let go.
    /// </summary>
    private void WatchShift(KeyEventArgs e, bool down)
    {
        if (e.Key is not (Key.LeftShift or Key.RightShift)) return;
        if (down && (IsTyping || tool is InkTool.Select or InkTool.Pick)) return;
        shiftOver = down;
        UpdateNoteHits();
    }

    private void Window_PreviewKeyUp(object sender, KeyEventArgs e) => WatchShift(e, down: false);

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        shiftOver = false;
        UpdateNoteHits();
    }

    /// <summary>Shift keeps an arrow straight, except an arrow begun with Shift to draw over the notes.</summary>
    private bool ArrowSnaps => Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) && !arrowOverNotes;
}

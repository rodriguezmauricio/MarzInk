using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using MarzInk.Core;
using static MarzInk.Shell.NativeMethods;
using WinForms = System.Windows.Forms;

namespace MarzInk.UI;

/// <summary>
/// Snip: what Win+Shift+S opens when MarzInk has it (his pick A, 10 Dec 2026). The screen freezes, a small bar at the
/// top picks Area, Window or Screen like the Snipping Tool, and dragging works at once. The copy goes to the clipboard
/// and the history like every MarzInk copy. "Draw on it" turns the still into the usual pen layer to mark it up first.
/// </summary>
public partial class InkWindow
{
    private bool snipping;
    private SnipMode snipMode;
    private List<RectI> snipWindows = new();
    private RectI? snipHover;
    private Border? snipBar;
    private TextBlock? snipHint;
    private readonly Dictionary<SnipMode, Border> snipButtons = new();

    public bool IsSnipping => snipping;

    /// <summary>Opens the snip on the monitor with the pointer: frozen, bar on top, on the mode used last.</summary>
    public void OpenSnip()
    {
        GetCursorPos(out var c);
        var bounds = WinForms.Screen.FromPoint(new System.Drawing.Point(c.X, c.Y)).Bounds;
        snipping = true;
        snipWindows = VisibleWindows(); // before anything of ours shows
        OpenOn(bounds, startFrozen: true, takeForeground: true);
        toolbar.Hide();
        SetTool(InkTool.Select);
        BuildSnipBar();
        var mode = Snip.ParseMode(manager.Settings.SnipMode);
        SetSnipMode(mode == SnipMode.Screen ? SnipMode.Area : mode);
        Log.Info($"Snip opened ({snipMode}, {snipWindows.Count} window(s) to pick from)");
    }

    private void SetSnipMode(SnipMode mode)
    {
        if (mode == SnipMode.Screen) { CopyAndClose(null); return; } // like the Snipping Tool: the whole screen at once
        snipMode = mode;
        manager.Settings.SnipMode = mode.ToString();
        manager.SaveSoon();
        snipHover = null;
        CancelDrag();
        foreach (var (m, b) in snipButtons)
        {
            b.Background = m == mode ? Theme.Accent : Brushes.Transparent;
            ((TextBlock)b.Child).Foreground = m == mode ? Theme.OnAccent : Theme.Cream;
        }
        if (snipHint != null)
            snipHint.Text = mode == SnipMode.Window
                ? "Click a window to copy it  ·  Enter: whole screen  ·  Esc: close"
                : "Drag to copy an area  ·  Enter: whole screen  ·  Esc: close";
    }

    /// <summary>Leaves the snip for the usual pen layer, on the same still: draw first, copy after.</summary>
    private void DrawOnSnip()
    {
        if (!snipping) return;
        snipping = false;
        snipHover = null;
        if (snipBar != null) ((Grid)Content).Children.Remove(snipBar);
        snipBar = null;
        toolbar.ShowOn(screen, scale);
        SetTool(InkTool.Frame);
        toolbar.SetStatus("Draw on it, then Ctrl+C copies it all (or S an area)");
        Log.Info("Snip: drawing on it first");
    }

    private void BuildSnipBar()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var mode in new[] { SnipMode.Area, SnipMode.Window, SnipMode.Screen })
        {
            var b = SnipButton(mode.ToString(), () => SetSnipMode(mode));
            snipButtons[mode] = b;
            row.Children.Add(b);
        }
        row.Children.Add(new Border { Width = 1, Background = Theme.Line, Margin = new Thickness(6, 4, 6, 4) });
        row.Children.Add(SnipButton("Draw on it", DrawOnSnip));
        snipHint = new TextBlock { Foreground = Theme.Meta, FontSize = 12, Margin = new Thickness(4, 6, 4, 0), HorizontalAlignment = HorizontalAlignment.Center };
        var stack = new StackPanel();
        stack.Children.Add(row);
        stack.Children.Add(snipHint);
        snipBar = new Border
        {
            Background = Theme.Glass,
            BorderBrush = Theme.Rim,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(5),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 14, 0, 0),
            Child = stack,
            Cursor = Cursors.Arrow,
        };
        TextElement.SetFontFamily(snipBar, new FontFamily("Segoe UI Variable Text, Segoe UI"));
        ((Grid)Content).Children.Add(snipBar); // last: above the area picker, so its clicks are its own
    }

    private Border SnipButton(string text, Action click)
    {
        var b = new Border
        {
            Padding = new Thickness(12, 6, 12, 6),
            Background = Brushes.Transparent,
            Child = new TextBlock { Text = text, FontSize = 13, Foreground = Theme.Cream },
        };
        b.MouseEnter += (_, _) => { if (b.Background != Theme.Accent) b.Background = Theme.Quiet; };
        b.MouseLeave += (_, _) => { if (b.Background != Theme.Accent) b.Background = Brushes.Transparent; };
        b.MouseLeftButtonDown += (_, e) => { e.Handled = true; click(); };
        return b;
    }

    /// <summary>Keys while snipping: Enter copies the whole screen, D draws on it, Esc closes. The pen's letters wait.</summary>
    private bool SnipKey(Key key, ModifierKeys modifiers)
    {
        if (modifiers.HasFlag(ModifierKeys.Control)) return false; // Ctrl+C and Ctrl+S work as always
        switch (key)
        {
            case Key.Enter: CopyAndClose(null); return true;
            case Key.D: DrawOnSnip(); return true;
            case Key.Escape: return false;
            default: return true;
        }
    }

    /// <summary>Window mode: the window under the pointer gets the dashed box, the rest goes dark.</summary>
    private void SnipHover(Point p)
    {
        var (px, py) = ScreenInk.PixelAt(p.X, p.Y, scale, screen.Width, screen.Height);
        var r = Snip.WindowAt(snipWindows, screen.X + px, screen.Y + py, new RectI(screen.X, screen.Y, screen.Width, screen.Height));
        if (r == snipHover) return;
        snipHover = r;
        if (r is not { } w)
        {
            SelectBox.Visibility = Visibility.Collapsed;
            ShadeAround(null);
            return;
        }
        var box = new Rect(w.X / scale, w.Y / scale, w.Width / scale, w.Height / scale);
        Canvas.SetLeft(SelectBox, box.X);
        Canvas.SetTop(SelectBox, box.Y);
        SelectBox.Width = box.Width;
        SelectBox.Height = box.Height;
        SelectBox.Visibility = Visibility.Visible;
        ShadeAround(box);
    }

    /// <summary>
    /// The windows a click can copy, top of the z-order first, by their visible frame (no invisible resize border):
    /// shown, not minimized, not cloaked (other virtual desktops, suspended apps), not click-through, not the desktop itself.
    /// </summary>
    private static List<RectI> VisibleWindows()
    {
        var list = new List<RectI>();
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) return true;
            if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            if (((long)GetWindowLongPtr(hwnd, GWL_EXSTYLE) & WS_EX_TRANSPARENT) != 0) return true;
            var name = new System.Text.StringBuilder(32);
            GetClassName(hwnd, name, name.Capacity);
            if (name.ToString() is "Progman" or "WorkerW") return true;
            RECT r;
            if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out r, System.Runtime.InteropServices.Marshal.SizeOf<RECT>()) != 0)
                GetWindowRect(hwnd, out r);
            if (r.Right - r.Left >= ScreenInk.MinSelection && r.Bottom - r.Top >= ScreenInk.MinSelection)
                list.Add(new RectI(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top));
            return true;
        }, IntPtr.Zero);
        return list;
    }
}

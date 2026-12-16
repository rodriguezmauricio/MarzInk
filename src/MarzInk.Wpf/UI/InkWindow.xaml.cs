using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MarzInk.Core;
using MarzInk.Shell;
using static MarzInk.Shell.NativeMethods;
using WinForms = System.Windows.Forms;

namespace MarzInk.UI;

/// <summary>
/// Draw on screen: a pen layer over one monitor, opened by its global shortcut. Live, it's see-through over the
/// running screen; frozen, it shows a still copy taken when it froze. "Copy area" (or Ctrl+C for the whole screen)
/// puts the pixels plus the ink, speech balloons and frames on the clipboard and closes. "Pick color" copies the code of
/// a clicked pixel, without the ink, and stays open. Every open starts with nothing drawn.
/// </summary>
public partial class InkWindow : Window
{
    private readonly IInkHost manager;
    private readonly InkToolbar toolbar;
    private readonly InkTextStrip strip;
    private System.Drawing.Rectangle screen; // the monitor, in physical pixels
    private double scale = 1;
    private BitmapSource? frozen;
    private InkTool tool = InkTool.Frame;
    private InkTool lastPen = InkTool.Pen;
    private int color = InkSettings.YellowColor; // pen, marker, arrow and notes start yellow (his ask, 7 Dec 2026)
    private int penSize;
    private Point? dragStart;
    private bool done, interactive;
    private Window? ghost; // the ink, click-through, while Use apps is on

    /// <summary>
    /// Not a WPF layered window (AllowsTransparency) on purpose: WPF copies every pixel of a layered window to the
    /// screen on each frame. This is a normal window whose client area DWM shows with WPF's alpha
    /// (<see cref="MakeSeeThrough"/>); on a 3440x1440 screen new ink showed up in about 11 ms instead of 19 (--ink-bench).
    /// It catches clicks everywhere, transparent or not.
    /// </summary>
    public InkWindow(IInkHost manager) : this(manager, new HistoryStore()) { }

    internal InkWindow(IInkHost manager, HistoryStore history)
    {
        this.manager = manager;
        this.history = history;
        InitializeComponent();
        Background = Brushes.Transparent;
        SourceInitialized += (_, _) => MakeSeeThrough();
        ScreenInk.UseColors(manager.Settings.InkColors); // the user's own five, before the bar draws its dots
        Candles.UseColors(manager.Settings.InkCandleUp, manager.Settings.InkCandleDown);
        Averages.Use(manager.Settings.InkCandleAverages);
        toolbar = new InkToolbar(this);
        strip = new InkTextStrip((Style)toolbar.Resources["InkButton"], place => SetTextPlace(place, RememberChoices), tone => SetTextTone(tone, RememberChoices));
        StripLayer.Children.Add(strip);
        formatStrip = new InkFormatStrip((Style)toolbar.Resources["InkButton"], look => SetTextLook(look));
        StripLayer.Children.Add(formatStrip);
        textPlace = InkText.ValidPlace(manager.Settings.InkTextPlace);
        textTone = InkText.ClampTone(manager.Settings.InkTextTone);
        penSize = ScreenInk.ClampSize(manager.Settings.InkPenSize);
        Closed += (_, _) => { toolbar.Close(); ghost?.Close(); };
        toolbar.SetVertical(manager.Settings.InkToolbarVertical);
        SetTool(InkTool.Frame); // opens ready to frame something, the tool used most
        StartAutosave();
        SetUpLinks();
        // The bar steps aside while something is being drawn (a drag on the layer), back on the button going up.
        Ink.GotMouseCapture += (_, _) => { if (typing == null) toolbar.FadeWhileDrawing(true); };
        Ink.LostMouseCapture += (_, _) => toolbar.FadeWhileDrawing(false);
    }

    public bool IsFrozen => frozen != null;
    public bool PassThrough { get; private set; }
    public InkTool Tool => tool;
    public int ColorIndex => color;
    private IntPtr Handle => new WindowInteropHelper(this).Handle;

    /// <summary>Opens on the monitor with the pointer, frozen or live as last used.</summary>
    public void Open()
    {
        GetCursorPos(out var c);
        OpenOn(WinForms.Screen.FromPoint(new System.Drawing.Point(c.X, c.Y)).Bounds, manager.Settings.InkFrozen, takeForeground: true);
    }

    internal void OpenOn(System.Drawing.Rectangle bounds, bool startFrozen, bool takeForeground, BitmapSource? startWith = null, bool fromHistory = false)
    {
        screen = bounds;
        interactive = takeForeground;
        if (startWith != null) ShowFrozen(startWith); // a copy from the history: its screen, not today's
        else if (startFrozen) ShowFrozen(CaptureScreen()); // before showing anything, so the copy is of the apps alone
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        SetWindowPos(hwnd, IntPtr.Zero, screen.X, screen.Y, screen.Width, screen.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        ShowActivated = takeForeground;
        Show();
        // Moving onto a monitor with another DPI makes WPF rescale the window; put it back on the exact pixels.
        SetWindowPos(hwnd, IntPtr.Zero, screen.X, screen.Y, screen.Width, screen.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        toolbar.ShowOn(screen, scale);
        if (takeForeground) TakeForeground();
        GuardEsc(true);
        UpdateFrame();
        StartStallWatch();
        if (!fromHistory && !snipping && CanBringBack) toolbar.SetStatus("Closed by mistake? Ctrl+Z brings your last drawing back");
        // Opened fresh: the last copies wait under the bar, one click away, until the first press on the layer.
        if (!fromHistory && !snipping && interactive && manager.Settings.InkShowRecent) toolbar.ShowRecent(history.List());
        Log.Info($"Draw on screen opened {(IsFrozen ? "frozen" : "live")} on a {screen.Width}x{screen.Height} screen");
    }

    /// <summary>The whole client area becomes "glass": DWM shows it with the alpha WPF draws. No corners, no border.</summary>
    private void MakeSeeThrough()
    {
        if (HwndSource.FromHwnd(Handle)?.CompositionTarget is { } target) target.BackgroundColor = Colors.Transparent;
        var all = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        DwmExtendFrameIntoClientArea(Handle, ref all);
        int square = DWMWCP_DONOTROUND, none = DWMWA_COLOR_NONE;
        DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref square, sizeof(int));
        DwmSetWindowAttribute(Handle, DWMWA_BORDER_COLOR, ref none, sizeof(int));
        LetAppsUnderneathDraw();
    }

    private void TakeForeground()
    {
        Activate();
        if (GetForegroundWindow() != Handle && !DesktopHost.ForceForeground(Handle)) Log.Warn("Draw on screen could not take keyboard focus");
        Ink.Focus();
    }

    /// <summary>
    /// The shortcut pressed while open: a put-away drawing comes back; back to drawing when clicks were going to the
    /// apps; otherwise the drawing is put away (a snip closes).
    /// </summary>
    public void ShortcutPressedAgain()
    {
        if (IsPutAway) BringBack();
        else if (PassThrough) SetPassThrough(false);
        else if (!EndTyping()) PutAway(); // while typing, finish first: the words go with the drawing
    }

    // ---------- Tools ----------

    public void SetTool(InkTool t)
    {
        if (t != InkTool.Pick) CancelPickFor();
        FinishNotes();
        if (PassThrough) SetPassThrough(false);
        if (t != InkTool.Select) CancelDrag();
        if (t != InkTool.Arrow) Unpick();
        EndAdjust();
        tool = t;
        if (t is InkTool.Pen or InkTool.Highlighter) lastPen = t;
        SelectLayer.Visibility = t == InkTool.Select ? Visibility.Visible : Visibility.Collapsed;
        if (t == InkTool.Select) ShadeAround(null);
        PickLayer.Visibility = t == InkTool.Pick ? Visibility.Visible : Visibility.Collapsed;
        UpdatePicking();
        Ink.Cursor = t == InkTool.Eraser ? EraserCursor : t == InkTool.Text ? Cursors.IBeam : t is InkTool.Balloon or InkTool.PathBubble or InkTool.Frame or InkTool.Arrow or InkTool.PathArrow or InkTool.Note or InkTool.Circle or InkTool.Line or InkTool.Steps ? Cursors.Cross : Cursors.Pen;
        if (t is InkTool.Pen or InkTool.Highlighter) Ink.DefaultDrawingAttributes = Attributes();
        toolbar.Refresh();
        if (t == InkTool.Select) toolbar.SetStatus($"Drag to copy an area. Esc or {KeyOf(InkAction.Select)} again: back to the pen");
        if (t == InkTool.Pick) toolbar.SetStatus($"Click to copy a color. Esc or {KeyOf(InkAction.Pick)} again: back to the pen");
    }

    internal void BackToPen()
    {
        SetTool(tool == InkTool.Eraser && beforeEraser is InkTool.Pen or InkTool.Highlighter ? beforeEraser : lastPen);
        toolbar.SetStatus("Back to the " + (lastPen == InkTool.Pen ? "pen" : "marker"));
    }

    private void PickTool(InkTool asked)
    {
        if (EscKey.SameToolBacksOut(tool, asked)) BackToPen();
        else SetTool(asked);
    }

    /// <summary>
    /// A color from the bar or Shift+1 to 6. With a frame or a balloon it paints those (line and box; see
    /// <see cref="SetTextTone"/>); with the pen, highlighter, arrow and sticky notes it is their ink; from the other
    /// tools it goes to the pen.
    /// </summary>
    public void SetColor(int index)
    {
        index = Math.Clamp(index, 0, ScreenInk.Colors.Length - 1);
        if (typing is InkLabel label) label.SetInk(index); // the words being typed take it too
        if (tool is InkTool.Frame or InkTool.Balloon or InkTool.PathBubble || typing is { TakesTextColor: true })
        {
            SetTextTone(index + 1, RememberChoices);
            return;
        }
        color = index;
        RecolorPicked(index);
        if (tool is InkTool.Select or InkTool.Pick or InkTool.Eraser) SetTool(InkTool.Pen);
        else SetTool(tool);
    }

    public int PenSize => penSize;

    internal IInkHost Host => manager;

    /// <summary>The colors changed in the settings: the bar, the pen and the strip take them at once.</summary>
    internal void ColorsChanged()
    {
        ScreenInk.UseColors(manager.Settings.InkColors);
        toolbar.BuildSwatches();
        if (tool is InkTool.Pen or InkTool.Highlighter) Ink.DefaultDrawingAttributes = Attributes();
        RefreshTools();
    }

    /// <summary>The tools on the bar (his favorites), in order: key 1 is the first.</summary>
    public InkTool[] ToolOrder => Bar.Order;

    /// <summary>How many of <see cref="ToolOrder"/> sit in the bar's first group; the rest are in the second.</summary>
    public int ToolGroupFirst => Bar.First;

    /// <summary>The tools kept off the bar, in the More menu.</summary>
    public InkTool[] ToolsInMore => Bar.More;

    private (InkTool[] Order, int First, InkTool[] More) Bar => MarzInk.Core.ToolOrder.Arrange(manager.Settings.InkToolOrder, manager.Settings.InkToolsInMore);

    /// <summary>A new order dragged on the bar (the first <paramref name="first"/> tools in the first group), kept for next time (not in the self-test).</summary>
    public void SetToolOrder(IReadOnlyList<InkTool> order, int first) => SetToolOrder(order, first, fromPreset: false);

    internal void SetToolOrder(IReadOnlyList<InkTool> order, int first, bool fromPreset)
    {
        var more = MarzInk.Core.ToolOrder.Names(MarzInk.Core.ToolOrder.Catalog.Where(t => !order.Contains(t)));
        var (safe, split, inMore) = MarzInk.Core.ToolOrder.Arrange(MarzInk.Core.ToolOrder.Names(order, first), more);
        var names = MarzInk.Core.ToolOrder.Names(safe, split);
        Log.Info($"Draw on screen: tool order {string.Join(", ", names)}; in More: {string.Join(", ", inMore)}");
        if (RememberChoices)
        {
            manager.Settings.InkToolOrder = names;
            manager.Settings.InkToolsInMore = MarzInk.Core.ToolOrder.Names(inMore);
            if (!fromPreset && manager.Settings.InkBarPreset != null) manager.Settings.InkBarPreset = BarPresets.Custom;
            manager.SaveSoon();
        }
        toolbar.ArrangeTools();
        toolbar.Refresh();
        toolbar.NotifyBarChanged();
    }

    /// <summary>Turns the toolbar between a row and a column, keeps the choice, and puts it back at its home spot.</summary>
    public void ToggleVertical()
    {
        bool vertical = !toolbar.Vertical;
        Log.Info($"Draw on screen: toolbar {(vertical ? "vertical" : "horizontal")}");
        toolbar.SetVertical(vertical);
        if (RememberChoices)
        {
            manager.Settings.InkToolbarVertical = vertical;
            manager.SaveSoon();
        }
        toolbar.ShowOn(screen, scale);
        // Said out loud, so a bar that turned by accident is easy to bring back.
        toolbar.SetStatus(vertical ? "Bar on the left. Right-click it > Bar at the top puts it back" : "Bar back at the top");
    }

    /// <summary>
    /// Puts the bar back the way it starts: a row at the top middle, open (not folded), place asked about again.
    /// For when a key or a click changed it by accident (his report, 11 Dec 2026: V and the fold, and no way back he knew).
    /// </summary>
    public void ResetBar()
    {
        Log.Info("Draw on screen: bar back to the start (row, open, top middle)");
        manager.Settings.InkBarCollapsed = false;
        manager.Settings.InkToolbarVertical = false;
        manager.Settings.InkBarRemember = null;
        manager.Settings.InkBarX = null;
        manager.Settings.InkBarY = null;
        manager.SaveSoon();
        toolbar.SetVertical(false);
        toolbar.Refresh();
        toolbar.ShowOn(screen, scale);
        toolbar.SetStatus("Bar back to the start: a row at the top, open");
    }

    /// <summary>Line size for the pen, highlighter and arrows; a size picked from the toolbar is kept for next time.</summary>
    public void SetPenSize(int size, bool remember = true)
    {
        penSize = ScreenInk.ClampSize(size);
        if (remember)
        {
            manager.Settings.InkPenSize = penSize;
            manager.SaveSoon();
        }
        if (tool is InkTool.Pen or InkTool.Highlighter) Ink.DefaultDrawingAttributes = Attributes();
        ResizePicked();
        toolbar.Refresh();
        toolbar.SetStatus($"{ScreenInk.SizeNames[penSize]} line");
    }

    private DrawingAttributes Attributes()
    {
        var c = (Color)ColorConverter.ConvertFromString(ScreenInk.Colors[color]);
        return tool == InkTool.Highlighter
            ? new DrawingAttributes { Color = c, IsHighlighter = true, StylusTip = StylusTip.Rectangle, IgnorePressure = true, FitToCurve = true,
                                      Width = ScreenInk.HighlighterWidthAt(penSize) / 2.5, Height = ScreenInk.HighlighterWidthAt(penSize) }
            : new DrawingAttributes { Color = c, Width = ScreenInk.PenWidthAt(penSize), Height = ScreenInk.PenWidthAt(penSize), FitToCurve = true };
    }

    // ---------- Drawing ----------

    // InkCanvas's own drawing (EditingMode Ink) paused at the start of every stroke with a mouse: it starts a real-time
    // renderer on each button press. Here each mouse move just adds a point to the stroke, which shows up in one frame.
    private Stroke? stroke;

    private void Ink_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        toolbar.HideRecent(); // the first press on the layer: drawing starts, the recent strip goes
        if (AdjustPress(e.GetPosition(Ink))) { e.Handled = true; return; } // adjusting a chart's line: a dot or done
        if (tool == InkTool.Select) return;
        // A click away only finishes the typing: no stray dot, balloon or note. With the frame tool a press away from
        // the frame starts the next frame at once (his ask, 13 Dec 2026): a click that doesn't drag leaves nothing,
        // as a frame too small to mean anything is dropped.
        if (EndTyping() && tool != InkTool.Frame) { e.Handled = true; return; }
        if (tool is InkTool.Balloon or InkTool.PathBubble or InkTool.Frame or InkTool.Note or InkTool.Text)
        {
            BeginPlacing(e.GetPosition(Ink));
            Ink.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (tool == InkTool.Arrow)
        {
            var at = e.GetPosition(Ink);
            if (!drawingsLocked && (AltHeld ? TryCopyArrow(at) : TryGrabArrow(at)))
            {
                Ink.CaptureMouse();
                e.Handled = true;
                return;
            }
            Unpick();
            arrowOverNotes = shiftOver; // begun with Shift to draw over the notes: Shift doesn't also keep it straight
            BeginArrow(at);
            Ink.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (tool == InkTool.PathArrow)
        {
            NoteInputWait(e);
            BeginPathArrow(e.GetPosition(Ink));
            Ink.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (tool == InkTool.Eraser)
        {
            BeginErase(e.GetPosition(Ink));
            Ink.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (IsShapeTool(tool))
        {
            BeginShape(e.GetPosition(Ink));
            Ink.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (tool == InkTool.Candles && CurrentPattern is { } pattern)
        {
            BeginStamp(pattern, e.GetPosition(Ink));
            Ink.CaptureMouse();
            e.Handled = true;
            return;
        }
        NoteInputWait(e);
        BeginStroke(e.GetPosition(Ink));
        WatchHold(e.GetPosition(Ink));
        Ink.CaptureMouse();
        e.Handled = true;
    }

    private void Ink_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (adjustGrab >= 0 && e.LeftButton == MouseButtonState.Pressed)
        {
            AdjustTo(e.GetPosition(Ink));
            return;
        }
        if (placing != null && e.LeftButton == MouseButtonState.Pressed)
        {
            PlaceTo(e.GetPosition(Ink));
            return;
        }
        if (arrow != null && e.LeftButton == MouseButtonState.Pressed)
        {
            ArrowTo(e.GetPosition(Ink), snap: ArrowSnaps);
            return;
        }
        if (pathArrow != null && e.LeftButton == MouseButtonState.Pressed)
        {
            NoteInputWait(e);
            PathArrowTo(e.GetPosition(Ink));
            return;
        }
        if (shape != null && e.LeftButton == MouseButtonState.Pressed)
        {
            ShapeTo(e.GetPosition(Ink), snap: ShiftHeld);
            return;
        }
        if (sweep != null && e.LeftButton == MouseButtonState.Pressed)
        {
            EraseAt(e.GetPosition(Ink));
            return;
        }
        if (stamp != null && e.LeftButton == MouseButtonState.Pressed)
        {
            StampTo(e.GetPosition(Ink));
            return;
        }
        if (editing && e.LeftButton == MouseButtonState.Pressed)
        {
            DragArrowTo(e.GetPosition(Ink), snap: ArrowSnaps);
            return;
        }
        if (e.LeftButton != MouseButtonState.Pressed) HoverArrows(e.GetPosition(Ink));
        if (stroke == null || e.LeftButton != MouseButtonState.Pressed) return;
        NoteInputWait(e);
        ExtendStroke(e.GetPosition(Ink));
        WatchHold(e.GetPosition(Ink));
    }

    // ---------- Lag diagnostics (summary in the log when the layer closes) ----------

    private readonly List<int> inputWaits = new();
    private int stalls, machinePauses, strokesDrawn;
    private volatile int captures; // screen grabs so far; a ping that waited through one isn't counted
    private double worstStall, worstPause;
    private System.Threading.Timer? stallWatch;

    /// <summary>How long a mouse message waited before the pen handled it: its Windows timestamp vs now.</summary>
    private void NoteInputWait(MouseEventArgs e)
    {
        int wait = Environment.TickCount - e.Timestamp;
        if (wait is >= 0 and < 10_000 && inputWaits.Count < 100_000) inputWaits.Add(wait);
    }

    /// <summary>
    /// Every 25 ms a background timer pings the pen's thread. A ping handled 50 ms+ late means MarzInk's UI thread
    /// was busy (logged with garbage collections); the timer itself firing 100 ms+ late means the whole PC was busy.
    /// </summary>
    private void StartStallWatch()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var gate = new object();
        TimeSpan lastTick = TimeSpan.Zero, reportedUntil = TimeSpan.Zero;
        int gcs = GC.CollectionCount(0);
        stallWatch = new System.Threading.Timer(_ =>
        {
            var now = clock.Elapsed;
            lock (gate)
            {
                double gap = lastTick == TimeSpan.Zero ? 0 : (now - lastTick).TotalMilliseconds - 25;
                lastTick = now;
                if (gap >= 100)
                {
                    machinePauses++;
                    worstPause = Math.Max(worstPause, gap);
                    Log.Info($"Draw on screen: Windows ran MarzInk's timer {gap:F0} ms late (the PC was busy)");
                }
            }
            int capturesBefore = captures;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                double late = (clock.Elapsed - now).TotalMilliseconds;
                // A freeze or copy grabs the whole screen on this thread on purpose; that isn't lag.
                if (late < 50 || now < reportedUntil || captures != capturesBefore) return;
                reportedUntil = clock.Elapsed;
                stalls++;
                worstStall = Math.Max(worstStall, late);
                int g = GC.CollectionCount(0);
                Log.Info($"Draw on screen: pen thread blocked {late:F0} ms (drawing: {(stroke != null && current != null ? $"yes, {current.Sum(s => s.StylusPoints.Count)} points" : "no")}, " +
                         $"{Ink.Strokes.Count} strokes, garbage collections since last report: {g - gcs})");
                gcs = g;
            });
        }, null, 100, 25);
    }

    private string LagSummary()
    {
        if (inputWaits.Count == 0) return $"no strokes; pen thread blocked {stalls}x (worst {worstStall:F0} ms), PC busy {machinePauses}x (worst {worstPause:F0} ms)";
        var sorted = inputWaits.OrderBy(w => w).ToList();
        return $"{strokesDrawn} strokes, {sorted.Count} mouse moves; mouse waited median {sorted[sorted.Count / 2]} ms, 95% under {sorted[(int)(sorted.Count * 0.95)]} ms, worst {sorted[^1]} ms; " +
               $"pen thread blocked 50 ms+ {stalls}x (worst {worstStall:F0} ms); PC busy 100 ms+ {machinePauses}x (worst {worstPause:F0} ms)";
    }

    private void Ink_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (adjustGrab >= 0) AdjustTo(e.GetPosition(Ink));
        else if (placing != null) PlaceTo(e.GetPosition(Ink));
        else if (arrow != null) ArrowTo(e.GetPosition(Ink), snap: ArrowSnaps);
        else if (shape != null) ShapeTo(e.GetPosition(Ink), snap: ShiftHeld);
        else if (pathArrow != null) PathArrowTo(e.GetPosition(Ink));
        else if (editing) DragArrowTo(e.GetPosition(Ink), snap: ArrowSnaps);
        else if (stroke != null) ExtendStroke(e.GetPosition(Ink));
        else if (sweep != null) EraseAt(e.GetPosition(Ink));
        else return;
        Ink.ReleaseMouseCapture(); // ends the stroke or the placing through LostMouseCapture
        e.Handled = true;
    }

    private void Ink_LostMouseCapture(object sender, MouseEventArgs e)
    {
        StopHold();
        adjustGrab = -1;
        stroke = null;
        stamp = null;
        EndErase();
        EndArrow();
        EndShape();
        EndPathArrow();
        EndArrowEdit();
        FinishPlacing();
    }

    internal void EndStroke() => stroke = null;
    internal int StrokeCount => Ink.Strokes.Count;

    /// <summary>The candle colors changed in Settings: every candle line and pattern draws again in them.</summary>
    internal void RedrawCandles()
    {
        foreach (var c in Ink.Strokes.Where(s => s is CandleStroke or PatternStroke)) c.DrawingAttributes = c.DrawingAttributes.Clone();
    }

    // ---------- Candle patterns (way B): pick one, click to stamp it, drag down to make it taller ----------

    private PatternStroke? stamp; // being placed, the button still down
    private double stampStartY;

    /// <summary>The pattern the candle pen stamps, by name; null: it draws a candle line.</summary>
    public string? PatternName { get; private set; }

    internal CandlePattern? CurrentPattern => CandlePatterns.Find(PatternName, manager.Settings.InkCandlePatterns);

    /// <summary>Picks what the candle pen does: a pattern's name, or null for the candle line. Takes the candle pen too.</summary>
    public void SetPattern(string? name)
    {
        PatternName = CandlePatterns.Find(name, manager.Settings.InkCandlePatterns)?.Name;
        SetTool(InkTool.Candles);
    }

    private void BeginStamp(CandlePattern pattern, Point at)
    {
        PatternStroke.PixelsPerDip = scale;
        stampStartY = at.Y;
        // A click centres the pattern on the pointer; a drag down from there sets its height.
        stamp = new PatternStroke(pattern, new Point(at.X, at.Y - CandlePatterns.DefaultHeight / 2), CandlePatterns.DefaultHeight, Ink.DefaultDrawingAttributes.Clone(), Charts.Parse(manager.Settings.InkChartKind));
        current = new List<Stroke> { stamp };
        board.Drew(current);
        Ink.Strokes.Add(stamp);
    }

    private void StampTo(Point to)
    {
        if (stamp == null || to.Y - stampStartY < 12) return;
        stamp.StylusPoints[0] = new StylusPoint(stamp.X, stampStartY);
        stamp.StretchTo(to.Y);
    }

    /// <summary>His last candle line saved as a pattern of his own (its last candles); returns its name, or null when there is no line.</summary>
    public string? SaveLastCandleLine()
    {
        if (Ink.Strokes.OfType<CandleStroke>().LastOrDefault() is not { } line) return null;
        var saved = manager.Settings.InkCandlePatterns;
        var name = CandlePatterns.NextName(saved.Select(p => p.Name).Concat(CandlePatterns.BuiltIn.Select(p => p.Name)));
        if (CandlePatterns.From(name, Candles.Along(line.Path, line.DrawingAttributes.Width)) is not { } pattern) return null;
        saved.Add(CandlePatterns.Save(pattern));
        manager.SaveSoon();
        Log.Info($"Draw on screen: saved candle pattern \"{name}\" ({pattern.Candles.Length} candles)");
        return name;
    }

    /// <summary>
    /// Points per piece of a long stroke. WPF re-smooths and redraws a whole stroke on every added point, and a
    /// scribble that crosses itself gets slower the longer it is: past ~5,000 points one point took seconds. A long
    /// stroke is therefore drawn as pieces of this many points, each starting where the last ended.
    /// </summary>
    private const int PiecePoints = 120;

    /// <summary>The last stroke's pieces. The history keeps each stroke as such a list, so Undo takes back all of it.</summary>
    private List<Stroke>? current;

    /// <summary>Starts a stroke with the current tool at <paramref name="p"/> (WPF units in this window). A click is a dot.</summary>
    internal void BeginStroke(Point p)
    {
        strokesDrawn++;
        var start = new StylusPointCollection(new[] { new StylusPoint(p.X, p.Y) });
        stroke = tool == InkTool.Candles
            ? new CandleStroke(start, Ink.DefaultDrawingAttributes.Clone(), Charts.Parse(manager.Settings.InkChartKind))
            : new Stroke(start, Ink.DefaultDrawingAttributes.Clone());
        current = new List<Stroke> { stroke };
        board.Drew(current);
        Ink.Strokes.Add(stroke);
    }

    internal void ExtendStroke(Point p)
    {
        if (stroke == null) return;
        var last = stroke.StylusPoints[^1];
        // Closer than 1.5 units adds nothing visible, only cost.
        if (Math.Abs(last.X - p.X) + Math.Abs(last.Y - p.Y) < 1.5) return;
        if (stroke.StylusPoints.Count >= PiecePoints && stroke is not CandleStroke) // candles: one line, each opens where the last closed
        {
            stroke = new Stroke(new StylusPointCollection(new[] { last }), stroke.DrawingAttributes.Clone());
            current!.Add(stroke);
            Ink.Strokes.Add(stroke);
        }
        stroke.StylusPoints.Add(new StylusPoint(p.X, p.Y));
    }

    /// <summary>Takes back the newest stroke, balloon or frame, or brings back one removed with its cross.</summary>
    public void Undo()
    {
        UndoCore();
        RefreshLinks();
    }

    private void UndoCore()
    {
        // An empty balloon that's open, or anything still being dragged out, is the newest thing: undoing it is all this
        // press does.
        bool onlyThat = placing != null || typing?.IsNothing == true;
        FinishNotes();
        if (onlyThat) return;
        if (board.Undo(pieces => pieces.Any(Ink.Strokes.Contains)) is not { } undone)
        {
            if (BringBackClosed()) return; // nothing left to undo: a drawing closed by mistake comes back
            if (Ink.Strokes.Count > 0) Ink.Strokes.RemoveAt(Ink.Strokes.Count - 1); // strokes added another way (self-test)
            return;
        }
        if (undone.Stroke is { } pieces)
        {
            if (pieces.Contains(stroke!)) stroke = null;
            foreach (var s in pieces.Where(Ink.Strokes.Contains).ToList()) Ink.Strokes.Remove(s);
            UnpickIfGone();
        }
        else if (undone.Erased is { } erased) // an eraser sweep: what it took comes back
        {
            foreach (var s in erased.SelectMany(p => p).Where(s => !Ink.Strokes.Contains(s))) Ink.Strokes.Add(s);
        }
        else if (undone.Balloon is { } note)
        {
            if (undone.Restored) NoteLayer.Children.Insert(board.NumberOf(note) - 1, note);
            else NoteLayer.Children.Remove(note);
            Renumber();
            MarkChanged();
        }
    }

    /// <summary>Brings back the newest thing Undo took back (a stroke, a balloon or frame, or a removal). Drawing,
    /// making or removing anything new ends what is left to redo.</summary>
    public void Redo()
    {
        RedoCore();
        RefreshLinks();
    }

    private void RedoCore()
    {
        FinishNotes();
        if (board.Redo() is not { } redone)
        {
            toolbar.SetStatus("Nothing to redo");
            return;
        }
        if (redone.Stroke is { } pieces)
        {
            foreach (var s in pieces.Where(s => !Ink.Strokes.Contains(s))) Ink.Strokes.Add(s);
        }
        else if (redone.Erased is { } erased) // the sweep again
        {
            foreach (var s in erased.SelectMany(p => p).Where(Ink.Strokes.Contains).ToList()) Ink.Strokes.Remove(s);
            UnpickIfGone();
        }
        else if (redone.Balloon is { } note)
        {
            if (redone.Restored) NoteLayer.Children.Insert(Math.Min(board.NumberOf(note) - 1, NoteLayer.Children.Count), note);
            else NoteLayer.Children.Remove(note);
            Renumber();
            MarkChanged();
        }
    }

    /// <summary>Removes all ink, balloons and frames.</summary>
    public void ClearInk()
    {
        FinishNotes();
        stroke = null;
        board.Clear();
        Ink.Strokes.Clear();
        Unpick();
        EndAdjust();
        NoteLayer.Children.Clear();
        Renumber();
        MarkChanged();
    }

    /// <summary>
    /// Clicks go to the apps under the ink (live only); the toolbar and the shortcut bring drawing back. Windows only
    /// lets clicks through a layered window, and WPF strips WS_EX_LAYERED from this one, so the pen layer hides and a
    /// click-through layered "ghost" shows the same strokes instead. Nothing is drawn meanwhile, so the ghost costs
    /// one redraw, not one per frame.
    /// </summary>
    public void SetPassThrough(bool on)
    {
        if (on == PassThrough || (on && IsFrozen)) return;
        FinishNotes();
        HideLoupe();
        PassThrough = on;
        if (on)
        {
            CancelDrag();
            ShowGhost();
            Hide();
        }
        else
        {
            Show();
            ghost?.Close();
            ghost = null;
            ghostNotes = null;
            if (interactive) TakeForeground();
        }
        toolbar.Refresh();
    }

    private void ShowGhost()
    {
        ghostNotes = new NotePicture(board.Balloons);
        var content = new Grid();
        content.Children.Add(new InkPresenter { Strokes = Ink.Strokes }); // the same strokes: undo and clear show up here too
        content.Children.Add(ghostNotes);
        ghost = new Window
        {
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent,
            Topmost = true, ShowInTaskbar = false, ShowActivated = false, Title = "Draw on screen ink",
            Content = content,
        };
        var hwnd = new WindowInteropHelper(ghost).EnsureHandle();
        long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
        SetWindowPos(hwnd, IntPtr.Zero, screen.X, screen.Y, screen.Width, screen.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        ghost.Show();
        SetWindowPos(hwnd, IntPtr.Zero, screen.X, screen.Y, screen.Width, screen.Height, SWP_NOZORDER | SWP_NOACTIVATE);
    }

    // ---------- Frozen or live ----------

    /// <summary>Freezes on a copy of what's under the ink right now, or goes back to the live screen. The ink stays.</summary>
    public void SetFrozen(bool on, bool remember = true)
    {
        if (on == IsFrozen) return;
        FinishNotes();
        if (on)
        {
            if (PassThrough) SetPassThrough(false);
            var shot = CaptureUnderneath();
            ShowFrozen(shot);
            Reappear();
        }
        else ShowFrozen(null);
        if (remember)
        {
            manager.Settings.InkFrozen = on;
            manager.SaveSoon();
        }
        toolbar.Refresh();
    }

    private void ShowFrozen(BitmapSource? shot)
    {
        frozen = shot;
        FrozenImage.Source = shot;
        FrozenImage.Visibility = shot == null ? Visibility.Collapsed : Visibility.Visible;
        UpdatePicking();
        if (HasDrawing) MarkChanged();
    }

    /// <summary>The monitor's pixels, whatever is on it (including this window if it's showing).</summary>
    private BitmapSource CaptureScreen()
    {
        captures++;
        using var bmp = new System.Drawing.Bitmap(screen.Width, screen.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(screen.X, screen.Y, 0, 0, screen.Size);
        var data = bmp.LockBits(new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, bmp.PixelFormat);
        try
        {
            var src = BitmapSource.Create(bmp.Width, bmp.Height, 96, 96, PixelFormats.Bgra32, null, data.Scan0, data.Stride * bmp.Height, data.Stride);
            src.Freeze();
            return src;
        }
        finally
        {
            bmp.UnlockBits(data);
            captures++; // pings posted during the grab are excused too
        }
    }

    /// <summary>The monitor without this window or its toolbar: both are hidden until DWM has drawn a frame without them.</summary>
    private BitmapSource CaptureUnderneath()
    {
        toolbar.Hide();
        Hide();
        DwmFlush();
        DwmFlush();
        return CaptureScreen();
    }

    private void Reappear()
    {
        Show();
        toolbar.ShowOn(screen, scale);
        if (interactive) TakeForeground();
    }

    // ---------- Copying ----------

    /// <summary>The pixels of <paramref name="area"/> (screen pixels from the monitor's top left) with the ink on top.</summary>
    internal BitmapSource Compose(BitmapSource shot, RectI area)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new TranslateTransform(-area.X / scale, -area.Y / scale));
            dc.DrawImage(shot, new Rect(0, 0, screen.Width / scale, screen.Height / scale));
            Ink.Strokes.Draw(dc);
            foreach (var note in board.Balloons) note.Draw(dc); // above the ink, as on screen; never a text box, cross or handle
            dc.Pop();
        }
        var bmp = new RenderTargetBitmap(area.Width, area.Height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }

    /// <summary>For the self-test: a live <see cref="Snapshot"/> leaves the layer hidden (a real copy closes it); show it again.</summary>
    internal void ShowAgain()
    {
        if (!IsVisible && !PassThrough && !done) Reappear();
    }

    /// <summary>The area as it would be copied: frozen, from the still copy; live, from a fresh capture under the ink.</summary>
    internal BitmapSource Snapshot(RectI area) => Compose(frozen ?? CaptureUnderneath(), area);

    /// <summary>Opens a folder in Explorer (made first if it is not there yet), with Use apps on so it can be used under the ink. A failure only goes to the log and the status line.</summary>
    internal void OpenFolder(string folder)
    {
        try
        {
            System.IO.Directory.CreateDirectory(folder);
            // The layer sits on top of every window: let the folder be seen and used under the ink (Use apps).
            if (IsFrozen) SetFrozen(false, remember: false);
            if (!PassThrough) SetPassThrough(true);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
            Log.Info($"Draw on screen: opened {folder}");
        }
        catch (Exception ex)
        {
            Log.Error("Draw on screen: could not open a folder", ex);
            toolbar.SetStatus("Couldn't open the folder. Details are in the log.");
        }
    }

    /// <summary>Where Save puts pictures (Pictures\MarzInk unless changed in Settings).</summary>
    internal string SavedFolder => manager.SaveFolder;

    /// <summary>Where the last copies are kept (%AppData%\MarzInk\history, the last 10).</summary>
    internal static string CopiesFolder => new HistoryStore().Directory;

    /// <summary>Writes the picture as a PNG with a time-stamped name; returns its path, or null when it could not.</summary>
    private string? SavePng(BitmapSource image)
    {
        try
        {
            var folder = manager.SaveFolder;
            System.IO.Directory.CreateDirectory(folder);
            var path = ScreenInk.SavePath(folder, DateTime.Now, System.IO.File.Exists);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var file = System.IO.File.Create(path)) encoder.Save(file);
            Log.Info($"Draw on screen: saved {path}");
            return path;
        }
        catch (Exception ex)
        {
            Log.Error("Draw on screen: save failed", ex);
            return null;
        }
    }

    /// <summary>
    /// Copies the area (null: the whole screen) with the ink to the clipboard, says so, and closes. With
    /// <paramref name="save"/>, also saves it as a PNG in the save folder (Pictures\MarzInk by default) and stays open.
    /// </summary>
    public void CopyAndClose(RectI? area, bool save = false, bool thenClose = false)
    {
        if (done) return;
        FinishNotes();
        if (PassThrough) SetPassThrough(false); // or the see-through copy of the ink would be in the capture, under the ink
        var r = area ?? new RectI(0, 0, screen.Width, screen.Height);
        BitmapSource image, shot;
        try
        {
            shot = frozen ?? CaptureUnderneath();
            image = Compose(shot, r);
        }
        catch (Exception ex)
        {
            Log.Error("Draw on screen: capture failed", ex);
            if (!IsVisible) Reappear();
            toolbar.SetStatus("Couldn't capture the screen. Details are in the log.");
            return;
        }
        done = true;
        Hide();
        try
        {
            string? saved = save || manager.Settings.InkSaveEveryCopy ? SavePng(image) : null;
            if (save && saved == null)
            {
                done = false;
                Reappear();
                toolbar.SetStatus("Couldn't save the picture. Details are in the log.");
                return;
            }
            Clipboard.SetImage(image);
            RememberInHistory(shot, image);
            int frames = board.Balloons.OfType<InkFrame>().Count(), stickies = board.Balloons.OfType<InkSticky>().Count();
            Log.Info($"Draw on screen: copied {r.Width}x{r.Height} px with {Ink.Strokes.Count} stroke(s), {board.Balloons.Count - frames - stickies} balloon(s), {frames} frame(s) and {stickies} sticky note(s)");
            string where = saved == null ? "" : ScreenInk.FriendlyFolder(System.IO.Path.GetDirectoryName(saved) ?? "", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            if (save && saved != null && !thenClose)
            {
                // Saving is a checkpoint: the drawing stays open to keep working on.
                done = false;
                Reappear();
                toolbar.SetStatus($"Saved in {where} and copied. Right-click the bar to open it");
                return;
            }
            toolbar.ShowOn(screen, scale);
            toolbar.SetStatus(saved != null ? $"Copied, and saved in {where}" : "Copied. Open it again from Recent (right-click)");
        }
        catch (Exception ex)
        {
            Log.Warn($"Draw on screen: clipboard busy ({ex.Message})");
            toolbar.ShowOn(screen, scale);
            toolbar.SetStatus("The clipboard is busy. Nothing was copied.");
        }
        // Leave the confirmation up for a moment (short: closing must feel instant).
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        timer.Tick += (_, _) => { timer.Stop(); Close(); };
        timer.Start();
    }

    // ---------- Selecting ----------

    private void SelectLayer_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (snipping && snipMode == SnipMode.Window)
        {
            e.Handled = true;
            SnipHover(e.GetPosition(SelectLayer));
            if (snipHover is { } window) CopyAndClose(window);
            return;
        }
        dragStart = e.GetPosition(SelectLayer);
        SelectLayer.CaptureMouse();
        UpdateBox(dragStart.Value);
        SelectBox.Visibility = Visibility.Visible;
        UpdateFrame(); // the box being dragged is the frame now
        e.Handled = true;
    }

    private void SelectLayer_MouseMove(object sender, MouseEventArgs e)
    {
        if (dragStart != null) UpdateBox(e.GetPosition(SelectLayer));
        else if (snipping && snipMode == SnipMode.Window) SnipHover(e.GetPosition(SelectLayer));
    }

    private void SelectLayer_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (dragStart is not { } a) return;
        var b = e.GetPosition(SelectLayer);
        CancelDrag();
        e.Handled = true;
        if (ScreenInk.Selection(a.X, a.Y, b.X, b.Y, scale, screen.Width, screen.Height) is { } area) CopyAndClose(area);
    }

    private void UpdateBox(Point p)
    {
        var a = dragStart!.Value;
        Canvas.SetLeft(SelectBox, Math.Min(a.X, p.X));
        Canvas.SetTop(SelectBox, Math.Min(a.Y, p.Y));
        SelectBox.Width = Math.Abs(p.X - a.X);
        SelectBox.Height = Math.Abs(p.Y - a.Y);
        ShadeAround(new Rect(Math.Min(a.X, p.X), Math.Min(a.Y, p.Y), SelectBox.Width, SelectBox.Height));
    }

    /// <summary>Darkens the whole layer except <paramref name="hole"/> (null: darkens all of it, before the drag starts).</summary>
    private void ShadeAround(Rect? hole)
    {
        var all = new RectangleGeometry(new Rect(0, 0, screen.Width / scale, screen.Height / scale));
        SelectShade.Data = hole is { } h ? new CombinedGeometry(GeometryCombineMode.Exclude, all, new RectangleGeometry(h)) : all;
    }

    private void CancelDrag()
    {
        dragStart = null;
        SelectBox.Visibility = Visibility.Collapsed;
        if (tool == InkTool.Select) ShadeAround(null);
        if (SelectLayer.IsMouseCaptured) SelectLayer.ReleaseMouseCapture();
        UpdateFrame();
    }

    // ---------- Keys ----------

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        WatchCtrl(e);
        WatchShift(e, down: true);
        if (PressKey(e.Key, Keyboard.Modifiers, e.IsRepeat)) e.Handled = true;
    }

    /// <summary>What a key does on the pen layer. True when the key is used up here. (The self-test calls it too.)</summary>
    internal bool PressKey(Key key, ModifierKeys modifiers, bool isRepeat = false)
    {
        // While typing in a balloon or a caption every key belongs to the text box, so no shortcut fires. Esc leaves the box
        // (while an input method is composing, Windows reports Esc as ImeProcessed and it stays the input method's).
        // Ctrl+Enter copies everything and closes, like Ctrl+C, also from inside a text box: the words are kept.
        // Ctrl+Enter: the whole screen with the drawing is copied, saved as a PNG and the pen closes (his ask, 13 Dec 2026).
        if (key == Key.Enter && modifiers.HasFlag(ModifierKeys.Control) && !isRepeat) { CopyAndClose(null, save: true, thenClose: true); return true; }
        if (snipping && (isRepeat || SnipKey(key, modifiers))) return true; // a held key does nothing on the snip
        if (typing != null)
        {
            if (typing is InkLabel && modifiers.HasFlag(ModifierKeys.Control) && key is Key.B or Key.I or Key.U)
            {
                var look = textLook;
                SetTextLook(key switch { Key.B => look with { Bold = !look.Bold }, Key.I => look with { Italic = !look.Italic }, _ => look with { Underline = !look.Underline } });
                return true;
            }
            // Esc uses the same one-step decision below; the other keys still belong to the editor.
            // Tab would move the keyboard off the box with the typing still open.
            if (key != Key.Escape) return key == Key.Tab;
        }
        bool ctrl = modifiers.HasFlag(ModifierKeys.Control), shift = modifiers.HasFlag(ModifierKeys.Shift);
        switch (key)
        {
            case Key.Escape when isRepeat: break; // a held Esc that left a text box mustn't go on to close
            case Key.Escape:
                switch (EscKey.Step(typing != null,
                    placing != null || arrow != null || shape != null || pathArrow != null || picked != null || adjusting != null || dragStart != null,
                    PassThrough, tool, snipping, shift))
                {
                    case EscStep.EndTyping: EndTyping(); break;
                    case EscStep.CancelAction:
                        if (placing != null) CancelPlacing();
                        else if (arrow != null) CancelArrow();
                        else if (shape != null) CancelShape();
                        else if (pathArrow != null) CancelPathArrow();
                        else if (picked != null) Unpick();
                        else if (adjusting != null) EndAdjust();
                        else if (dragStart != null) CancelDrag();
                        break;
                    case EscStep.LeaveUseApps: SetPassThrough(false); break;
                    case EscStep.BackToPen: BackToPen(); break;
                    case EscStep.Close: Close(); break;
                    case EscStep.PutAway: PutAway(); break;
                }
                break;
            case Key.Back when picked != null: RemovePicked(); break;
            case Key.Z when ctrl && shift: Redo(); break;
            case Key.Y when ctrl: Redo(); break;
            case Key.Z when ctrl: Undo(); break;
            case Key.C when ctrl: CopyAndClose(null); break;
            case Key.S when ctrl: CopyAndClose(null, save: true); break;
            case Key.Delete when shift: ClearInk(); break; // everything at once (Undo brings it all back)
            case Key.Delete: DeleteUnderPointer(); break;
            // Letters: the user's own keys (Settings), the usual ones otherwise (see KeyMap).
            case >= Key.A and <= Key.Z when !ctrl && !shift && KeyMap.ActionOf(Keys, (char)('A' + (key - Key.A))) is { } action: Do(action); break;
            // Colors are Shift with the number row. (With Shift, the number pad sends arrow and paging keys instead.)
            case >= Key.D1 and <= Key.D6 when shift: SetColor(key - Key.D1); break;
            // The numbered tools, in the order dragged on the bar (see ToolOrder).
            case >= Key.D1 and <= Key.D9 when !ctrl && MarzInk.Core.ToolOrder.At(ToolOrder, key - Key.D1 + 1) is { } numbered: PickTool(numbered); break;
            case >= Key.NumPad1 and <= Key.NumPad9 when !ctrl && MarzInk.Core.ToolOrder.At(ToolOrder, key - Key.NumPad1 + 1) is { } numbered: PickTool(numbered); break;
            default: return false;
        }
        return true;
    }

    /// <summary>The letter keys in use: the user's own from the settings.</summary>
    internal Dictionary<InkAction, char> Keys => KeyMap.Normalize(manager.Settings.InkKeys);

    /// <summary>The letter for <paramref name="action"/>, for tooltips and the menu.</summary>
    public string KeyOf(InkAction action) => Keys[action].ToString();

    private void Do(InkAction action)
    {
        switch (action)
        {
            case InkAction.Pen: SetTool(InkTool.Pen); break;
            case InkAction.Highlighter: SetTool(InkTool.Highlighter); break;
            case InkAction.Select: PickTool(InkTool.Select); break;
            case InkAction.Pick: PickTool(InkTool.Pick); break;
            case InkAction.Balloon: PickTool(InkTool.Balloon); break;
            case InkAction.Arrow: PickTool(InkTool.Arrow); break;
            case InkAction.Note: PickTool(InkTool.Note); break;
            case InkAction.Text: PickTool(InkTool.Text); break;
            case InkAction.Eraser: ToggleEraser(); break;
            case InkAction.Lock: ToggleLock(); break;
            case InkAction.Freeze: SetFrozen(!IsFrozen); break;
            case InkAction.UseApps: SetPassThrough(true); break;
            case InkAction.LineSize: SetPenSize(ScreenInk.NextSize(penSize), RememberChoices); break;
            case InkAction.TextPlace: SetTextPlace(InkText.NextPlace(textPlace), RememberChoices); break;
            case InkAction.Color: SetTextTone(InkText.NextTone(textTone), RememberChoices); break;
        }
    }

    /// <summary>A letter changed in the settings: the bar's tooltips and menu follow.</summary>
    internal void KeysChanged() => toolbar.ArrangeTools();

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        StopPutAway();
        stallWatch?.Dispose();
        StopCtrlWatch();
        CancelPickFor();
        HideLoupe();
        Log.Info($"Draw on screen closed: {LagSummary()}");
    }

    internal IntPtr ToolbarHandle => new WindowInteropHelper(toolbar).Handle;
    internal InkToolbar Toolbar => toolbar;

    /// <summary>
    /// For the ink self-test: a red zigzag (straight segments, so the middle of one is a known red pixel, e.g.
    /// (260, 230)) and a yellow highlighter line at y = 330. In WPF units from the screen's top left.
    /// </summary>
    internal void AddTestStrokes()
    {
        Point P(double x, double y) => new(x, y);
        SetColor(0);
        SetTool(InkTool.Pen);
        var pen = new Stroke(new StylusPointCollection(new[] { P(140, 260), P(220, 200), P(300, 260), P(380, 200), P(460, 260), P(540, 200) }))
            { DrawingAttributes = Ink.DefaultDrawingAttributes.Clone() };
        pen.DrawingAttributes.FitToCurve = false;
        SetColor(1);
        SetTool(InkTool.Highlighter);
        var marker = new Stroke(new StylusPointCollection(new[] { P(140, 330), P(560, 330) })) { DrawingAttributes = Ink.DefaultDrawingAttributes.Clone() };
        Ink.Strokes.Add(pen);
        Ink.Strokes.Add(marker);
        SetColor(0);
        SetTool(InkTool.Pen);
    }

    /// <summary>
    /// For `--ink-bench`: draws one long stroke through the same code a mouse uses (<see cref="BeginStroke"/>,
    /// <see cref="ExtendStroke"/>), several points per tick like a fast mouse, and reports per second how late the
    /// points were handled (the pen's thread being busy) as the stroke grows, plus CPU.
    /// </summary>
    internal async Task<string> BenchmarkAsync(TimeSpan length)
    {
        SetColor(0);
        SetTool(InkTool.Pen);
        BeginStroke(new Point(100, 300));
        int gc0 = GC.CollectionCount(0);
        var seconds = new List<(int Points, double Worst, double Sum, int N)>();
        var proc = System.Diagnostics.Process.GetCurrentProcess();
        var cpu0 = proc.TotalProcessorTime;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double width = Math.Max(400, ActualWidth - 200);
        using (new System.Threading.Timer(_ =>
        {
            var posted = clock.Elapsed;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                var late = (clock.Elapsed - posted).TotalMilliseconds;
                int s = (int)posted.TotalSeconds;
                while (seconds.Count <= s) seconds.Add((0, 0, 0, 0));
                // About 500 points a second, like a real scribble (the user's long stroke reached 3,550 points).
                for (int i = 0; i < 8; i++)
                {
                    double t = clock.Elapsed.TotalSeconds + i * 0.0005;
                    // A scribble: crosses itself over and over in one area, like the user's slow stroke.
                    ExtendStroke(new Point(400 + 250 * Math.Sin(t * 23), 400 + 180 * Math.Sin(t * 17)));
                }
                var b = seconds[s];
                seconds[s] = (Ink.Strokes.Sum(x => x.StylusPoints.Count), Math.Max(b.Worst, late), b.Sum + late, b.N + 1);
            });
        }, null, 0, 4))
        {
            await Task.Delay(length);
        }
        stroke = null;
        proc.Refresh();
        double cpu = (proc.TotalProcessorTime - cpu0).TotalMilliseconds / clock.Elapsed.TotalMilliseconds * 100;
        return string.Join(" | ", seconds.Select((b, i) => $"{i + 1}s: {b.Points} pts, late avg {b.Sum / Math.Max(1, b.N):F1} worst {b.Worst:F0} ms")) +
               $" | CPU {cpu:F0}% of a core, {GC.CollectionCount(0) - gc0} garbage collections";
    }

    /// <summary>
    /// For `--ink-bench`: how long the start of a stroke takes to show up on the real screen. Starts a red pen stroke
    /// the way a mouse press does (<see cref="BeginStroke"/>), then reads that screen pixel (GDI, which sees what DWM
    /// composed) until it turns red.
    /// </summary>
    internal async Task<string> ScreenLatencyAsync(int trials)
    {
        SetColor(0);
        SetTool(InkTool.Pen);
        var times = new List<double>();
        int missed = 0;
        for (int i = 0; i < trials; i++)
        {
            double x = 150 + i * 25, y = 450;
            int sx = screen.X + (int)Math.Round(x * scale), sy = screen.Y + (int)Math.Round(y * scale);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            BeginStroke(new Point(x, y));
            double ms = await Task.Run(() =>
            {
                while (clock.ElapsedMilliseconds < 1000)
                {
                    var hdc = GetDC(IntPtr.Zero);
                    uint c;
                    try { c = GetPixel(hdc, sx, sy); }
                    finally { ReleaseDC(IntPtr.Zero, hdc); }
                    if ((c & 0xFF) > 170 && ((c >> 8) & 0xFF) < 90) return clock.Elapsed.TotalMilliseconds;
                }
                return double.NaN;
            });
            stroke = null;
            if (double.IsNaN(ms)) missed++; else times.Add(ms);
            await Task.Delay(60);
        }
        if (times.Count == 0) return $"ink never reached the screen ({missed} tries)";
        times.Sort();
        return $"ink on screen after median {times[times.Count / 2]:F0} ms, worst {times[^1]:F0} ms{(missed > 0 ? $", {missed} never showed" : "")}";
    }

    /// <summary>For the ink self-test: whether a screen point lands on this window (it catches clicks there).</summary>
    internal bool Catches(int x, int y)
    {
        var hit = GetAncestor(WindowFromPoint(new POINT { X = x, Y = y }), GA_ROOT);
        return hit == Handle || (ghost != null && hit == new WindowInteropHelper(ghost).Handle);
    }
}

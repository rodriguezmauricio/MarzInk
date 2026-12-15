using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MarzInk.Core;
using static MarzInk.Shell.NativeMethods;

namespace MarzInk.UI;

/// <summary>
/// Draw on screen's tools, in their own window: it never takes the keyboard from the pen layer, and it stays
/// clickable while the pen layer lets clicks through to the apps.
/// </summary>
public partial class InkToolbar : Window
{
    private readonly InkWindow ink;
    private readonly List<Ellipse> swatches = new();
    private readonly DispatcherTimer statusTimer = new() { Interval = TimeSpan.FromSeconds(2.5) };
    private bool placed;

    public InkToolbar(InkWindow ink)
    {
        this.ink = ink;
        InitializeComponent();
        BuildSwatches();
        DressButtons();
        foreach (var (button, tool) in NumberedButtons()) HookDrag(button, tool);
        ArrangeTools();
        ApplyLabels();
        ToolTipService.SetShowOnDisabled(AppsButton, true);
        statusTimer.Tick += (_, _) =>
        {
            statusTimer.Stop();
            StatusPill.Visibility = Visibility.Collapsed;
        };
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
            HwndSource.FromHwnd(hwnd)?.AddHook(PassEmptyPoints);
        };
    }

    /// <summary>
    /// The window is bigger than what it shows: room for the shadow, and empty corners beside a wide panel under a
    /// narrow bar or a column. A shadow's faint pixels still took the press, so drawing could not start near the bar or
    /// at the screen's edge beside it (his report, 11 Dec 2026). Only the bar and its open panels take the mouse now;
    /// anywhere else the press goes to the drawing layer under it (same thread, so HTTRANSPARENT reaches it).
    /// </summary>
    private IntPtr PassEmptyPoints(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WM_NCHITTEST || Mouse.Captured != null) return IntPtr.Zero; // a drag of the bar keeps the mouse
        long l = lParam.ToInt64();
        var at = PointFromScreen(new Point((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF)));
        if (HitArea.Takes(SolidBoxes(), at.X, at.Y)) return IntPtr.Zero;
        handled = true;
        return new IntPtr(HTTRANSPARENT);
    }

    /// <summary>What the window shows that can be clicked: the bar, and the panels under it while open. The status pill
    /// only tells something, so a press on it draws.</summary>
    private IEnumerable<RoundBox> SolidBoxes()
    {
        foreach (var box in new[] { Bar, PenPanel, RecentPanel, AskPanel })
        {
            if (box.Visibility != Visibility.Visible || box.ActualWidth <= 0) continue;
            var r = box.TransformToAncestor(this).TransformBounds(new Rect(box.RenderSize));
            yield return new RoundBox(r.X, r.Y, r.Width, r.Height, box.CornerRadius.TopLeft);
        }
    }

    /// <summary>The color dots under the bar, in the colors in use (the user's own, from the settings).</summary>
    public void BuildSwatches()
    {
        swatches.Clear();
        Swatches.Children.Clear();
        for (int i = 0; i < ScreenInk.Colors.Length; i++)
        {
            int index = i;
            var dot = new Ellipse { Width = 16, Height = 16, StrokeThickness = 2, Fill = (Brush)new BrushConverter().ConvertFromString(ScreenInk.Colors[i])! };
            var button = new Button { Style = (Style)Resources["InkButton"], Content = dot, Width = 28, ToolTip = $"Color {i + 1} (Shift+{i + 1})" };
            button.Click += (_, _) => ink.SetColor(index);
            swatches.Add(dot);
            Swatches.Children.Add(button);
        }
    }

    /// <summary>The ring around a dark dot (black) that is not in use: light enough to see it on the graphite bar.</summary>
    private static readonly Brush DarkRing = new SolidColorBrush(Color.FromArgb(0x73, 0xE9, 0xE1, 0xCF));

    private RectI screenRect;

    /// <summary>
    /// Shows the toolbar at the top middle of the screen the first time (left middle as a column), or where it was last
    /// left when the user asked for that; where the user put it after that while this layer is open.
    /// </summary>
    public void ShowOn(System.Drawing.Rectangle screen, double scale)
    {
        if (Owner == null && ink.IsVisible) Owner = ink;
        FadeWhileDrawing(false, at: TimeSpan.Zero); // never shown again still faded out
        screenRect = new RectI(screen.X, screen.Y, screen.Width, screen.Height);
        Show();
        if (placed) return;
        placed = true;
        UpdateLayout();
        var hwnd = new WindowInteropHelper(this).Handle;
        GetWindowRect(hwnd, out var r);
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        int x = Vertical ? screen.X + (int)(4 * scale) : screen.X + (screen.Width - w) / 2;
        int y = Vertical ? screen.Y + (screen.Height - h) / 2 : screen.Y + (int)(4 * scale);
        var s = ink.Host.Settings;
        if (s.InkBarRemember == true && s.InkBarX is { } sx && s.InkBarY is { } sy && BarPlace.Fits(sx, sy, w, h, screenRect))
            (x, y) = (sx, sy);
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    /// <summary>
    /// While a stroke, frame, arrow or shape is being dragged the bar fades out quickly, so it never sits in the way,
    /// and comes back when the button goes up (his ask, 13 Dec 2026). The fade starts after a short wait, so a plain
    /// click never makes the bar blink. Faded out it is fully clear, so it takes no clicks. Typing never fades it.
    /// </summary>
    public void FadeWhileDrawing(bool drawing, TimeSpan? at = null)
    {
        if (drawing == fadedForDrawing && at == null) return;
        fadedForDrawing = drawing;
        var fade = drawing
            ? new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(110)) { BeginTime = TimeSpan.FromMilliseconds(140) }
            : new System.Windows.Media.Animation.DoubleAnimation(1, at ?? TimeSpan.FromMilliseconds(150));
        BeginAnimation(OpacityProperty, fade);
    }

    private bool fadedForDrawing;

    /// <summary>The bar was let go after a drag: onto the nearest edge when close, then kept (or asked about once).</summary>
    private void Dropped()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        GetWindowRect(hwnd, out var r);
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        var (x, y) = BarPlace.Snap(r.Left, r.Top, w, h, screenRect);
        if (x != r.Left || y != r.Top) SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        var s = ink.Host.Settings;
        s.InkBarX = x;
        s.InkBarY = y;
        ink.Host.SaveSoon();
        if (s.InkBarRemember == null && !askedThisTime)
        {
            askedThisTime = true;
            AskPanel.Visibility = Visibility.Visible;
        }
    }

    private bool askedThisTime;

    private void Answer(bool? remember)
    {
        AskPanel.Visibility = Visibility.Collapsed;
        if (remember == null) return; // not now: asked again another time
        ink.Host.Settings.InkBarRemember = remember;
        ink.Host.SaveSoon();
        SetStatus(remember.Value ? "The bar opens here from now on (Settings to change)" : "The bar opens at the top (Settings to change)");
    }

    private void AskYes_Click(object sender, RoutedEventArgs e) => Answer(true);
    private void AskLater_Click(object sender, RoutedEventArgs e) => Answer(null);
    private void AskNever_Click(object sender, RoutedEventArgs e) => Answer(false);

    // ---------- Folded: only the grip, the fold button and the tool in use ----------

    private void Collapse_Click(object sender, RoutedEventArgs e)
    {
        ink.Host.Settings.InkBarCollapsed = !ink.Host.Settings.InkBarCollapsed;
        ink.Host.SaveSoon();
        Refresh();
        SetStatus(ink.Host.Settings.InkBarCollapsed ? "Bar folded. The arrow button opens it again" : "Bar open");
    }

    private void ApplyFold()
    {
        bool folded = ink.Host.Settings.InkBarCollapsed;
        CollapseGlyph.Icon = folded ? "Expand" : "Collapse";
        CollapseButton.ToolTip = folded ? "Open the bar" : "Fold the bar";
        foreach (var child in Tools.Children.OfType<FrameworkElement>())
            if (child != Grip && child != CollapseButton && child != DrawWell && child != ShapeWell && child != MoreWell)
                child.Visibility = folded ? Visibility.Collapsed : Visibility.Visible;
        // Folded on a tool from More, the lit More button stands for it.
        MoreWell.Visibility = !folded || ink.ToolsInMore.Contains(ink.Tool) ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (button, tool) in NumberedButtons())
            button.Visibility = !folded || tool == ink.Tool ? Visibility.Visible : Visibility.Collapsed;
        // A group with none of its tools showing (folded on a tool of the other group, or on a screen tool) goes too.
        DrawWell.Visibility = DrawTools.Children.OfType<UIElement>().Any(b => b.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
        ShapeWell.Visibility = ShapeTools.Children.OfType<UIElement>().Any(b => b.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
        if (folded) PenPanel.Visibility = Visibility.Collapsed;
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => InkSettingsWindow.ShowOnce(ink, ink.Host);

    /// <summary>Redraws which tool, color, size and mode are on: an orange tint behind, the icon in ember.</summary>
    public void Refresh()
    {
        On(PenButton, ink.Tool == InkTool.Pen);
        On(HighlighterButton, ink.Tool == InkTool.Highlighter);
        On(SelectButton, ink.Tool == InkTool.Select);
        On(BalloonButton, ink.Tool == InkTool.Balloon);
        On(FrameButton, ink.Tool == InkTool.Frame);
        On(PickButton, ink.Tool == InkTool.Pick);
        On(ArrowButton, ink.Tool == InkTool.Arrow);
        On(CandlesButton, ink.Tool == InkTool.Candles);
        On(NoteButton, ink.Tool == InkTool.Note);
        On(TextButton, ink.Tool == InkTool.Text);
        On(CircleButton, ink.Tool == InkTool.Circle);
        On(LineButton, ink.Tool == InkTool.Line);
        On(StepsButton, ink.Tool == InkTool.Steps);
        On(PathArrowButton, ink.Tool == InkTool.PathArrow);
        On(PathBubbleButton, ink.Tool == InkTool.PathBubble);
        On(MoreButton, ink.ToolsInMore.Contains(ink.Tool));
        On(EraserButton, ink.Tool == InkTool.Eraser);
        EraserButton.ToolTip = $"Eraser ({ink.KeyOf(InkAction.Eraser)}): sweep over a line to take it, Undo brings it back";
        // Frames and balloons have a color of their own (C); the ink tools share the pen's.
        bool notes = ink.Tool is InkTool.Frame or InkTool.Balloon or InkTool.PathBubble;
        int lit = notes ? ink.TextTone - 1 : ink.ColorIndex;
        for (int i = 0; i < swatches.Count; i++)
            swatches[i].Stroke = i == lit ? Theme.Cream : ScreenInk.IsDark(ScreenInk.Colors[i]) ? DarkRing : Theme.Quiet;
        // The highlighter's band shows the color it will paint, so it never reads as the pen.
        HighlighterGlyph.SolidBrush = swatches.Count > 0 ? swatches[ScreenInk.ClampColor(ink.ColorIndex)].Fill : null;
        // Colors (and the line size, for what draws a line) open in the panel under the bar, so the bar never changes length.
        PenPanel.Visibility = ink.Tool is InkTool.Pen or InkTool.Highlighter or InkTool.Arrow or InkTool.Candles or InkTool.Frame or InkTool.Balloon or InkTool.Text
            or InkTool.Circle or InkTool.Line or InkTool.Steps or InkTool.PathArrow or InkTool.PathBubble ? Visibility.Visible : Visibility.Collapsed;
        SizeButton.Visibility = SizeDivider.Visibility = notes || ink.Tool == InkTool.Text ? Visibility.Collapsed : Visibility.Visible;
        SizeGlyph.Icon = $"Size{ink.PenSize}";
        PatternButton.Visibility = PatternDivider.Visibility = ink.Tool == InkTool.Candles ? Visibility.Visible : Visibility.Collapsed;
        PatternText.Text = ink.PatternName == null ? "Line  \u25BE" : $"{ink.PatternName}  \u25BE";
        SizeButton.ToolTip = $"Line: {ScreenInk.SizeNames[ink.PenSize].ToLowerInvariant()} ({ink.KeyOf(InkAction.LineSize)})";
        On(ModeButton, ink.IsFrozen);
        ModeButton.ToolTip = ink.IsFrozen ? $"Back to live ({ink.KeyOf(InkAction.Freeze)})" : $"Freeze ({ink.KeyOf(InkAction.Freeze)})";
        On(AppsButton, ink.PassThrough);
        AppsButton.IsEnabled = !ink.IsFrozen;
        // Drawing again has no key of its own: the layer is hidden then, and the way back is the global shortcut.
        AppsButton.ToolTip = ink.IsFrozen ? $"Use apps ({ink.KeyOf(InkAction.UseApps)}): only while live" : ink.PassThrough ? "Draw again (the shortcut)" : $"Use apps ({ink.KeyOf(InkAction.UseApps)}, or hold Ctrl)";
        On(LockButton, ink.DrawingsLocked);
        LockButton.ToolTip = ink.DrawingsLocked
            ? $"Drawings locked ({ink.KeyOf(InkAction.Lock)}): every press draws, even on a frame or an arrow. Press to edit them again"
            : $"Lock drawings ({ink.KeyOf(InkAction.Lock)}): draw over frames, notes and arrows without grabbing them";
        ApplyFold();
    }

    // ---------- The numbered tools: their order, keys and dragging ----------

    private IEnumerable<(Button Button, InkTool Tool)> NumberedButtons() => new[]
    {
        (PenButton, InkTool.Pen), (HighlighterButton, InkTool.Highlighter), (ArrowButton, InkTool.Arrow), (CandlesButton, InkTool.Candles), (TextButton, InkTool.Text),
        (FrameButton, InkTool.Frame), (BalloonButton, InkTool.Balloon), (NoteButton, InkTool.Note),
        (LineButton, InkTool.Line), (CircleButton, InkTool.Circle), (StepsButton, InkTool.Steps),
        (PathArrowButton, InkTool.PathArrow), (PathBubbleButton, InkTool.PathBubble),
    };


    // ---------- Faces: the icon, a short word under it, and the number key on the numbered tools ----------

    private readonly List<(Button Button, FrameworkElement Glyph, TextBlock? Word, TextBlock? Number)> faces = new();
    private readonly Dictionary<Button, TextBlock> numbers = new();

    /// <summary>Wraps each tool's icon with its word (and its number badge for the numbered tools).</summary>
    private void DressButtons()
    {
        foreach (var (button, tool) in NumberedButtons()) Dress(button, ToolOrder.Label(tool), numbered: true);
        Dress(SelectButton, ToolOrder.Label(InkTool.Select));
        Dress(PickButton, ToolOrder.Label(InkTool.Pick));
        Dress(MoreButton, "More");
        Dress(ModeButton, "Freeze");
        Dress(AppsButton, "Apps");
        Dress(LockButton, "Lock");
        Dress(UndoButton, "Undo");
        Dress(RedoButton, "Redo");
        Dress(ClearButton, "Clear");
        Dress(SaveButton, "Save");
        Dress(CopyAllButton, "Copy");
        Dress(SettingsButton, null);
        Dress(CloseButton, null);
    }

    private void Dress(Button button, string? word, bool numbered = false)
    {
        var glyph = (FrameworkElement)button.Content;
        button.Content = null;
        var face = new Grid();
        face.Children.Add(glyph);
        TextBlock? label = null, number = null;
        if (word != null)
        {
            label = new TextBlock { Text = word, FontSize = 9.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 5) };
            // The word takes the icon's color (cream, grey, ember when on, dark on the orange button), a little softer.
            label.SetBinding(TextBlock.ForegroundProperty, new Binding(nameof(Button.Foreground)) { Source = button });
            if (button != CopyAllButton) label.Opacity = 0.8;
            else label.FontWeight = FontWeights.Medium;
            face.Children.Add(label);
        }
        if (numbered)
        {
            number = new TextBlock { FontSize = 8.5, FontFamily = new FontFamily("Cascadia Mono, Consolas"), Foreground = Theme.Number, IsHitTestVisible = false };
            numbers[button] = number;
            face.Children.Add(number);
        }
        button.Content = face;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.VerticalContentAlignment = VerticalAlignment.Stretch;
        faces.Add((button, glyph, label, number));
    }

    /// <summary>Words under the icons (a taller, wider bar) or icons only, from the settings.</summary>
    public void ApplyLabels()
    {
        bool words = ink.Host.Settings.InkBarLabels;
        foreach (var (button, glyph, word, number) in faces)
        {
            bool small = button == SettingsButton || button == CloseButton;
            button.Width = button == CopyAllButton ? (words ? 56 : 48) : small ? 30 : words ? 46 : 36;
            button.Height = words ? 48 : 36;
            // The button's template centres its content at its own size, so the face must be as big as the button:
            // otherwise the icon, the word and the number all pile up in the middle.
            if (glyph.Parent is Grid face)
            {
                face.Width = button.Width;
                face.Height = button.Height;
            }
            glyph.HorizontalAlignment = HorizontalAlignment.Center;
            glyph.VerticalAlignment = words && word != null ? VerticalAlignment.Top : VerticalAlignment.Center;
            glyph.Margin = words && word != null ? new Thickness(0, 8, 0, 0) : new Thickness(0);
            if (word != null) word.Visibility = words ? Visibility.Visible : Visibility.Collapsed;
            if (number != null)
            {
                number.HorizontalAlignment = HorizontalAlignment.Right;
                number.VerticalAlignment = words ? VerticalAlignment.Top : VerticalAlignment.Bottom;
                number.Margin = words ? new Thickness(0, 3, 6, 0) : new Thickness(0, 0, 4, 1);
            }
        }
        CollapseButton.Height = words ? 48 : 36;
        placed = false;
    }

    private Button ButtonOf(InkTool tool) => NumberedButtons().First(b => b.Tool == tool).Button;

    /// <summary>Puts the numbered tools in the saved order and writes each one's number in its tooltip.</summary>
    public void ArrangeTools()
    {
        var order = ink.ToolOrder;
        int split = ink.ToolGroupFirst;
        DrawTools.Children.Clear();
        ShapeTools.Children.Clear();
        // The first group (keys 1 and on) is the first well, the rest the second; a tool can sit in either.
        for (int i = 0; i < order.Length; i++) (i < split ? DrawTools : ShapeTools).Children.Add(ButtonOf(order[i]));
        foreach (var (button, tool) in NumberedButtons())
        {
            var number = ToolOrder.NumberOf(order, tool);
            if (numbers.TryGetValue(button, out var badge)) badge.Text = $"{number}";
            string letter = tool switch
            {
                InkTool.Pen => $" or {ink.KeyOf(InkAction.Pen)}", InkTool.Highlighter => $" or {ink.KeyOf(InkAction.Highlighter)}",
                InkTool.Balloon => $" or {ink.KeyOf(InkAction.Balloon)}", InkTool.Arrow => $" or {ink.KeyOf(InkAction.Arrow)}",
                InkTool.Note => $" or {ink.KeyOf(InkAction.Note)}", InkTool.Text => $" or {ink.KeyOf(InkAction.Text)}", _ => "",
            };
            button.ToolTip = number is { } n
                ? $"{ToolOrder.Name(tool)} ({n}{letter}) · drag to move it (also to the other group) · right-click to take it off the bar"
                : $"{ToolOrder.Name(tool)}{(letter.Length > 0 ? $" ({letter[4..]})" : "")} · drag to move it · right-click to take it off the bar";
        }
        MoreButton.ToolTip = "More tools: every tool, star the ones you want on the bar";
        SelectButton.ToolTip = $"Copy an area ({ink.KeyOf(InkAction.Select)})";
        PickButton.ToolTip = $"Pick a color ({ink.KeyOf(InkAction.Pick)})";
        Grip.ToolTip = "Move (drag) · Right-click: turn the bar";
    }

    private Button? dragged;
    private Point dragFrom;
    private bool reordering;

    private void HookDrag(Button button, InkTool tool)
    {
        StackPanel Group() => (StackPanel)button.Parent;
        button.PreviewMouseLeftButtonDown += (_, e) =>
        {
            dragged = button;
            dragFrom = e.GetPosition(this);
            reordering = false;
        };
        button.PreviewMouseMove += (_, e) =>
        {
            if (dragged != button || e.LeftButton != MouseButtonState.Pressed) return;
            if (!reordering && (e.GetPosition(this) - dragFrom).Length < 6) return;
            if (!reordering)
            {
                reordering = true;
                button.CaptureMouse();
                button.Opacity = 0.6;
            }
            var group = Group();
            // Over the other group's well: the tool moves into that group (a group always keeps one tool).
            var other = group == DrawTools ? ShapeTools : DrawTools;
            var otherWell = other == DrawTools ? DrawWell : ShapeWell;
            var onOther = e.GetPosition(otherWell);
            if (group.Children.Count > 1 && onOther.X >= 0 && onOther.Y >= 0 && onOther.X < otherWell.ActualWidth && onOther.Y < otherWell.ActualHeight)
            {
                group.Children.Remove(button);
                other.Children.Insert(SlotIn(other, e.GetPosition(other), button, other.Children.Count), button);
                button.CaptureMouse(); // taking it out of the row drops the capture
                return;
            }
            // The slot under the pointer, along its group's row (or column when the bar stands up).
            int to = SlotIn(group, e.GetPosition(group), button, group.Children.Count - 1);
            int from = group.Children.IndexOf(button);
            if (to == from) return;
            group.Children.RemoveAt(from);
            group.Children.Insert(to, button);
            button.CaptureMouse();
        };
        button.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (dragged != button) return;
            dragged = null;
            if (!reordering) return; // a plain click: the button's own Click picks the tool
            reordering = false;
            e.Handled = true;
            button.Opacity = 1;
            button.ReleaseMouseCapture();
            var order = DrawTools.Children.OfType<Button>().Concat(ShapeTools.Children.OfType<Button>())
                .Select(b => NumberedButtons().First(n => n.Button == b).Tool).ToArray();
            ink.SetToolOrder(order, DrawTools.Children.Count);
            ArrangeTools();
            SetStatus($"{ToolOrder.Name(tool)} is now {ToolOrder.NumberOf(order, tool)}");
        };
    }

    /// <summary>The slot under <paramref name="at"/> in a group's row (or column), from 0 to <paramref name="last"/>.</summary>
    private int SlotIn(StackPanel group, Point at, Button button, int last)
    {
        double along = Vertical ? at.Y : at.X, size = Vertical ? button.ActualHeight : button.ActualWidth;
        return Math.Clamp((int)(along / Math.Max(1, size)), 0, Math.Max(0, last));
    }

    /// <summary>Puts the second group first: its tools take the first numbers.</summary>
    private void SwapGroups()
    {
        var (order, first) = ToolOrder.SwapGroups(ink.ToolOrder, ink.ToolGroupFirst);
        ink.SetToolOrder(order, first);
        ArrangeTools();
        SetStatus($"Groups swapped: {ToolOrder.Name(order[0])} is now 1");
    }

    private void On(Button button, bool on)
    {
        button.Background = on ? Theme.ToolOn : Brushes.Transparent;
        // The screen tools are quieter (grey) when off; the drawing tools and shapes are cream.
        bool quiet = button == SelectButton || button == PickButton || button == ModeButton || button == AppsButton || button == LockButton;
        button.Foreground = on ? Theme.Ember : quiet ? Theme.Meta : Theme.Cream;
        if (numbers.TryGetValue(button, out var badge)) badge.Foreground = on ? Theme.Ember : Theme.Number;
        // The word of the tool that is on reads at full strength (5.8:1 on the tint); the others are a little softer.
        foreach (var face in faces.Where(f => f.Button == button && f.Word != null)) face.Word!.Opacity = on ? 1 : 0.8;
    }

    /// <summary>A short message under the tools, gone after a moment.</summary>
    public void SetStatus(string text)
    {
        StatusText.Text = text;
        StatusPill.Visibility = Visibility.Visible;
        statusTimer.Stop();
        statusTimer.Start();
    }

    /// <summary>For the self-test: the tools row's width and height (WPF units), and every word that shows on the toolbar.</summary>
    internal Size ToolsSize => new(Tools.ActualWidth, Tools.ActualHeight);

    internal Size PanelSize => new(Tools.ActualWidth + 14, Tools.ActualHeight + 14);

    internal List<string> VisibleWords()
    {
        var words = new List<string>();
        void Walk(DependencyObject d)
        {
            if (d is UIElement { IsVisible: false }) return;
            if (d is TextBlock { Text.Length: > 0 } t) words.Add(t.Text);
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Walk(VisualTreeHelper.GetChild(d, i));
        }
        Walk(this);
        return words;
    }

    /// <summary>For the self-test: every button has a "Name (key)" or "Name (the shortcut)" tooltip.</summary>
    internal List<string> ButtonTips()
    {
        var tips = new List<string>();
        void Walk(DependencyObject d)
        {
            if (d is FrameworkElement { ToolTip: string tip } f && (f is Button || f.Cursor == Cursors.SizeAll)) tips.Add(tip);
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Walk(VisualTreeHelper.GetChild(d, i));
        }
        Walk(this);
        return tips;
    }

    private void Grip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // A double-click no longer turns the bar (his pick, 11 Dec 2026: only the right-click menu does).
        if (e.ClickCount == 1)
        {
            GetWindowRect(new WindowInteropHelper(this).Handle, out var before);
            DragMove(); // returns when the button is let go
            GetWindowRect(new WindowInteropHelper(this).Handle, out var after);
            if (after.Left != before.Left || after.Top != before.Top) Dropped();
        }
    }

    // ---------- Right-click menu: every tool with its key, so the menu also teaches the keys ----------

    private static MenuItem KeepOpen(MenuItem item)
    {
        item.StaysOpenOnClick = true;
        return item;
    }

    private void Bar_ContextMenuOpening(object sender, ContextMenuEventArgs e) =>
        Bar.ContextMenu = BuildBarMenu(e.OriginalSource as DependencyObject);

    private ContextMenu BuildBarMenu(DependencyObject? source)
    {
        var menu = new ContextMenu { Style = (Style)Resources["BarMenu"], PlacementTarget = Bar };
        MenuItem Item(string header, string key, Action run, bool on = false)
        {
            var item = new MenuItem { Style = (Style)Resources["BarMenuItem"], Header = header, InputGestureText = key, IsChecked = on };
            item.Click += (_, _) => run();
            menu.Items.Add(item);
            return item;
        }
        void Line() => menu.Items.Add(new Separator { Style = (Style)Resources["BarMenuLine"] });

        var order = ink.ToolOrder;
        // Right-click on a tool of the bar: it can come off (it stays in More).
        if (ToolUnder(source) is { } under && order.Contains(under))
        {
            Item($"Take {ToolOrder.Name(under)} off the bar", "", () => SetOnBar(under, false)).IsEnabled = order.Length > 1;
            Item("More tools", "", OpenMore);
            Line();
        }
        foreach (var t in order.Where(t => t is not (InkTool.Pen or InkTool.Highlighter)))
            Item(ToolOrder.Name(t), $"{ToolOrder.NumberOf(order, t)}", () => ink.SetTool(t), ink.Tool == t);
        Line();
        Item("Copy an area", ink.KeyOf(InkAction.Select), () => ink.SetTool(InkTool.Select), ink.Tool == InkTool.Select);
        Item("Pick a color", ink.KeyOf(InkAction.Pick), () => ink.SetTool(InkTool.Pick), ink.Tool == InkTool.Pick);
        string FreezeHeader() => ink.IsFrozen ? "Back to live" : "Freeze the screen";
        string LockHeader() => ink.DrawingsLocked ? "Edit drawings again" : "Lock drawings (draw over them)";
        var freeze = KeepOpen(Item(FreezeHeader(), ink.KeyOf(InkAction.Freeze), () => ToggleFreezeFromMenu(menu), ink.IsFrozen));
        var useApps = Item("Use apps", ink.KeyOf(InkAction.UseApps), () => ink.SetPassThrough(true));
        useApps.IsEnabled = !ink.IsFrozen;
        freeze.Click += (_, _) =>
        {
            freeze.Header = FreezeHeader();
            freeze.IsChecked = ink.IsFrozen;
            useApps.IsEnabled = !ink.IsFrozen;
        };
        var drawingsLock = KeepOpen(Item(LockHeader(), ink.KeyOf(InkAction.Lock), ink.ToggleLock, ink.DrawingsLocked));
        drawingsLock.Click += (_, _) =>
        {
            drawingsLock.Header = LockHeader();
            drawingsLock.IsChecked = ink.DrawingsLocked;
        };
        Line();
        Item("Highlighter", $"{ink.KeyOf(InkAction.Highlighter)} or {ToolOrder.NumberOf(order, InkTool.Highlighter)}", () => ink.SetTool(InkTool.Highlighter), ink.Tool == InkTool.Highlighter);
        Item("Pen", $"{ink.KeyOf(InkAction.Pen)} or {ToolOrder.NumberOf(order, InkTool.Pen)}", () => ink.SetTool(InkTool.Pen), ink.Tool == InkTool.Pen);
        Item($"Line: {ScreenInk.SizeNames[ink.PenSize].ToLowerInvariant()}", ink.KeyOf(InkAction.LineSize), () => ink.SetPenSize(ScreenInk.NextSize(ink.PenSize)));
        Item("Next color", "Shift+1 to 6", () => ink.SetColor((ink.ColorIndex + 1) % ScreenInk.Colors.Length));
        Item("Swap the two groups", "", SwapGroups);
        Line();
        Item(Vertical ? "Bar at the top" : "Bar on the left", "", ink.ToggleVertical);
        Item("Save as PNG", "Ctrl+S", () => ink.CopyAndClose(null, save: true));
        Item("Copy all and close", "Ctrl+C", () => ink.CopyAndClose(null));
        Item("Save, copy and close", "Ctrl+Enter", () => ink.CopyAndClose(null, save: true, thenClose: true));
        var recent = ink.RecentCopies();
        if (recent.Count > 0)
        {
            var open = new MenuItem { Style = (Style)Resources["BarMenuItem"], Header = "Open recent", IsEnabled = !ink.HasDrawing,
                ToolTip = ink.HasDrawing ? "Clear or copy this drawing first" : "Your last drawings, editable" };
            open.Click += (_, _) => ShowRecent(recent, force: true);
            ToolTipService.SetShowOnDisabled(open, true);
            menu.Items.Add(open);
        }
        Item("Open saved pictures", "", () => ink.OpenFolder(ink.SavedFolder)).ToolTip = ink.SavedFolder;
        Item("Open recent drawings", "", () => ink.OpenFolder(InkWindow.CopiesFolder)).ToolTip = "The last 10 drawings, one folder each";
        Line();
        Item(ink.Host.Settings.InkBarCollapsed ? "Open the bar" : "Fold the bar", "", () => Collapse_Click(this, new RoutedEventArgs()));
        Item("Put the bar back to normal", "", ink.ResetBar);
        Item("Settings", "", () => InkSettingsWindow.ShowOnce(ink, ink.Host));
        Item("How it works", "", () => HelpWindow.ShowOnce(this));
        return menu;
    }

    private void ToggleFreezeFromMenu(ContextMenu menu)
    {
        if (ink.IsFrozen || !menu.IsOpen)
        {
            ink.SetFrozen(!ink.IsFrozen);
            return;
        }

        // Hide the popup during the screen capture, then put it back where it was.
        var position = Bar.PointFromScreen(menu.PointToScreen(new Point()));
        menu.Visibility = Visibility.Hidden;
        menu.IsOpen = false;
        try { ink.SetFrozen(true); }
        finally { menu.Visibility = Visibility.Visible; }

        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.RelativePoint;
        menu.HorizontalOffset = position.X;
        menu.VerticalOffset = position.Y;
        menu.IsOpen = true;
    }

    public bool Vertical { get; private set; }

    /// <summary>Lays the tools out in a row or a column. The pen panel and the status pill stay under the tools either way, as a row.</summary>
    public void SetVertical(bool vertical)
    {
        Vertical = vertical;
        var o = vertical ? Orientation.Vertical : Orientation.Horizontal;
        Tools.Orientation = o;
        foreach (var panel in new[] { DrawTools, ShapeTools, ScreenTools, FixTools, FinishTools }) panel.Orientation = o;
        Grip.Width = vertical ? double.NaN : 22;
        Grip.Height = vertical ? 22 : double.NaN;
        Grip.LayoutTransform = vertical ? new RotateTransform(90) : Transform.Identity;
        // The groups' gaps turn with the bar: 6 between wells, 10 before the finish buttons.
        foreach (var well in new[] { DrawWell, ShapeWell, MoreWell, ScreenWell, FixWell }) well.Margin = vertical ? new Thickness(0, 6, 0, 0) : new Thickness(6, 0, 0, 0);
        FinishTools.Margin = vertical ? new Thickness(0, 10, 0, 0) : new Thickness(10, 0, 0, 0);
        CopyAllButton.Margin = vertical ? new Thickness(0, 2, 0, 0) : new Thickness(2, 0, 0, 0);
        SettingsButton.Margin = vertical ? new Thickness(0, 8, 0, 0) : new Thickness(8, 0, 0, 0);
        // Standing up, every button takes the widest one's width, so the column is straight.
        foreach (var (button, _, _, _) in faces)
            button.HorizontalAlignment = vertical ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
        placed = false; // place it again: top middle for a row, left middle for a column
    }
    private void Pen_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Pen);
    private void Highlighter_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Highlighter);
    private void Select_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Select);
    private void Balloon_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Balloon);
    private void Arrow_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Arrow);
    private void Candles_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Candles);
    private void Note_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Note);
    private void Text_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Text);
    private void Frame_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Frame);
    private void Circle_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Circle);
    private void Line_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Line);
    private void Steps_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Steps);
    private void PathArrow_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.PathArrow);
    private void PathBubble_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.PathBubble);
    private void More_Click(object sender, RoutedEventArgs e) => OpenMore();

    // ---------- More: every tool, a star puts it on the bar or takes it off ----------

    /// <summary>The numbered tool whose button holds <paramref name="d"/>, or null.</summary>
    private InkTool? ToolUnder(DependencyObject? d)
    {
        for (; d != null; d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            foreach (var (button, tool) in NumberedButtons())
                if (d == button) return tool;
        return null;
    }

    /// <summary>Puts a tool on the bar (at the end of its kind's group) or takes it off; the numbers follow.</summary>
    private void SetOnBar(InkTool tool, bool on)
    {
        var order = ink.ToolOrder;
        if (order.Contains(tool) == on) return;
        var (next, first) = ToolOrder.Toggle(order, ink.ToolGroupFirst, tool);
        if (next.Length == order.Length) return; // the last tool stays
        ink.SetToolOrder(next, first);
        ArrangeTools();
        Refresh();
        SetStatus(on ? $"{ToolOrder.Name(tool)} is on the bar{(ToolOrder.NumberOf(next, tool) is { } n ? $" as {n}" : "")}" : $"{ToolOrder.Name(tool)} is in More now");
    }

    private InkTool? starHit;

    private void OpenMore()
    {
        var menu = new ContextMenu { Style = (Style)Resources["BarMenu"], PlacementTarget = MoreButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        FillMore(menu);
        menu.IsOpen = true;
    }

    /// <summary>The More menu's rows: by group, each tool with its icon, name, number (on the bar) and star.</summary>
    private void FillMore(ContextMenu menu)
    {
        menu.Items.Clear();
        var order = ink.ToolOrder;
        foreach (var (head, tools) in new[] { ("DRAW", ToolOrder.Catalog.Where(ToolOrder.Draws)), ("SHAPES", ToolOrder.Catalog.Where(t => !ToolOrder.Draws(t))) })
        {
            menu.Items.Add(new MenuItem { Style = (Style)Resources["MoreMenuHead"], Header = head });
            foreach (var t in tools)
            {
                bool onBar = order.Contains(t);
                var row = new Grid { MinWidth = 230 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
                var item = new MenuItem { Style = (Style)Resources["MoreMenuItem"], Header = row, IsChecked = ink.Tool == t };
                var glyph = new InkGlyph { Icon = IconOf(t), VerticalAlignment = VerticalAlignment.Center };
                glyph.SetBinding(InkGlyph.ForegroundProperty, new Binding(nameof(MenuItem.Foreground)) { Source = item });
                row.Children.Add(glyph);
                var name = new TextBlock { Text = ToolOrder.Name(t), VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
                Grid.SetColumn(name, 1);
                row.Children.Add(name);
                var number = new TextBlock { Text = $"{ToolOrder.NumberOf(order, t)}", Foreground = Theme.Number, FontSize = 10.5,
                    FontFamily = new FontFamily("Cascadia Mono, Consolas"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
                Grid.SetColumn(number, 2);
                row.Children.Add(number);
                // The star: a wide, easy target on the right of the row.
                var star = new Border { Background = Brushes.Transparent, Width = 34, Height = 32, ToolTip = onBar ? "On the bar: click to take it off" : "Click to put it on the bar" };
                star.Child = new InkGlyph { Icon = onBar ? "StarOn" : "Star", Foreground = onBar ? Theme.Star : Theme.Faint, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                star.PreviewMouseLeftButtonDown += (_, _) => starHit = t;
                Grid.SetColumn(star, 3);
                row.Children.Add(star);
                item.Click += (_, _) =>
                {
                    if (starHit == t)
                    {
                        starHit = null;
                        SetOnBar(t, !ink.ToolOrder.Contains(t));
                        FillMore(menu);
                        return;
                    }
                    starHit = null;
                    menu.IsOpen = false;
                    ink.SetTool(t);
                };
                menu.Items.Add(item);
            }
        }
        menu.Items.Add(new Separator { Style = (Style)Resources["BarMenuLine"] });
        menu.Items.Add(new MenuItem { Style = (Style)Resources["MoreMenuHead"], Header = "Star = on the bar, with a number key. Click a name to use it." });
    }

    /// <summary>The bar icon of a numbered tool.</summary>
    private static string IconOf(InkTool tool) => tool switch
    {
        InkTool.Highlighter => "Highlighter",
        InkTool.Balloon => "Balloon",
        _ => tool.ToString(),
    };
    private void Pick_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Pick);
    private void CopyAll_Click(object sender, RoutedEventArgs e) => ink.CopyAndClose(null);
    private void Eraser_Click(object sender, RoutedEventArgs e) => ink.ToggleEraser();

    private void Lock_Click(object sender, RoutedEventArgs e) => ink.ToggleLock();
    private void Undo_Click(object sender, RoutedEventArgs e) => ink.Undo();
    private void Redo_Click(object sender, RoutedEventArgs e) => ink.Redo();
    private void Clear_Click(object sender, RoutedEventArgs e) => ink.ClearInk();
    private void Mode_Click(object sender, RoutedEventArgs e) => ink.SetFrozen(!ink.IsFrozen);
    private void Apps_Click(object sender, RoutedEventArgs e) => ink.SetPassThrough(!ink.PassThrough);
    private void Size_Click(object sender, RoutedEventArgs e) => ink.SetPenSize(ScreenInk.NextSize(ink.PenSize));

    /// <summary>The candle pen's menu: draw a line, stamp a known pattern or one of his, or save his last line as a pattern.</summary>
    private void Pattern_Click(object sender, RoutedEventArgs e) => BuildPatternMenu().IsOpen = true;

    private ContextMenu BuildPatternMenu()
    {
        var menu = new ContextMenu { Style = (Style)Resources["BarMenu"], PlacementTarget = PatternButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        MenuItem Item(string header, Action run, bool on = false, bool enabled = true)
        {
            var item = new MenuItem { Style = (Style)Resources["BarMenuItem"], Header = header, IsChecked = on, IsEnabled = enabled };
            item.Click += (_, _) => run();
            menu.Items.Add(item);
            return item;
        }
        void Line() => menu.Items.Add(new Separator { Style = (Style)Resources["BarMenuLine"] });
        var patternItems = new List<(MenuItem Item, string? Name)>();
        void Pattern(string header, string? name)
        {
            var item = KeepOpen(Item(header, () =>
            {
                ink.SetPattern(name);
                foreach (var choice in patternItems)
                    choice.Item.IsChecked = ink.PatternName == choice.Name;
            }, ink.PatternName == name));
            patternItems.Add((item, name));
        }

        Pattern("Line (drag)", null);
        Line();
        foreach (var p in CandlePatterns.BuiltIn) Pattern(p.Name, p.Name);
        var mine = ink.Host.Settings.InkCandlePatterns.Select(CandlePatterns.Load).Where(p => p != null).ToList();
        if (mine.Count > 0)
        {
            Line();
            foreach (var p in mine) Pattern(p!.Name, p.Name);
        }
        Line();
        // Moving averages over candle lines: each turns on or off here (periods and colors in Settings).
        foreach (var spec in ink.Host.Settings.InkCandleAverages)
        {
            var avg = spec;
            var item = KeepOpen(Item($"Show {avg.Name}", () =>
            {
                avg.On = !avg.On;
                ink.Host.SaveSoon();
                Averages.Use(ink.Host.Settings.InkCandleAverages);
                ink.RedrawCandles();
                SetStatus($"{avg.Name} {(avg.On ? "on" : "off")} (periods and colors in Settings)");
            }, avg.On));
            item.Click += (_, _) => item.IsChecked = avg.On;
        }
        Line();
        Item("Save my last candle line as a pattern", () =>
        {
            var name = ink.SaveLastCandleLine();
            SetStatus(name == null ? "Draw a candle line first" : $"Saved as \"{name}\". Rename it in Settings");
            if (name != null) ink.SetPattern(name);
        });
        Line();
        Item("Tip: right-click a chart for its type, indicators and Adjust line", () => { }, enabled: false);
        return menu;
    }
    // ---------- Open recent: the last copies under the bar ----------

    /// <summary>Shows up to five of the last copies under the bar, newest first; nothing when there are none.</summary>
    public void ShowRecent(IReadOnlyList<HistoryEntry> entries, bool force = false)
    {
        RecentItems.Children.Clear();
        var now = DateTime.Now;
        foreach (var entry in entries.Take(5))
        {
            var face = new StackPanel { Margin = new Thickness(4, 2, 4, 2) };
            if (Thumbnail(entry.Thumbnail) is { } picture)
                face.Children.Add(new Border { CornerRadius = new CornerRadius(6), ClipToBounds = true, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
                    Child = new Image { Source = picture, Width = 112, Height = 63, Stretch = Stretch.UniformToFill } });
            face.Children.Add(new TextBlock { Text = HistoryStore.Label(entry.When, now), FontSize = 10.5, Foreground = Theme.Meta, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
            if (entry.Draft)
                face.Children.Add(new TextBlock { Text = HistoryStore.DraftLabel, FontSize = 9, Foreground = Theme.Meta, HorizontalAlignment = HorizontalAlignment.Center });
            var button = new Button { Style = (Style)Resources["InkButton"], Width = double.NaN, Height = double.NaN, Content = face, ToolTip = "Open it again, editable" };
            var chosen = entry;
            button.Click += (_, _) =>
            {
                if (!ink.OpenHere(chosen)) SetStatus(ink.HasDrawing ? "Clear or copy this drawing first" : "Couldn't open that copy. Details are in the log.");
            };
            RecentItems.Children.Add(button);
        }
        RecentPanel.Visibility = RecentItems.Children.Count > 0 && (force || !ink.HasDrawing) ? Visibility.Visible : Visibility.Collapsed;
    }

    public void HideRecent()
    {
        if (RecentPanel.Visibility != Visibility.Visible) return;
        RecentPanel.Visibility = Visibility.Collapsed;
        RecentItems.Children.Clear();
    }

    private void RecentHide_Click(object sender, RoutedEventArgs e) => HideRecent();

    /// <summary>A small copy of a thumbnail, read whole so the file isn't held open (old copies get deleted).</summary>
    private static System.Windows.Media.Imaging.BitmapImage? Thumbnail(string path)
    {
        try
        {
            if (!System.IO.File.Exists(path)) return null;
            var image = new System.Windows.Media.Imaging.BitmapImage();
            image.BeginInit();
            image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 224;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex)
        {
            Log.Warn($"History: no thumbnail {path}: {ex.Message}");
            return null;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e) => ink.CopyAndClose(null, save: true);
    private void Close_Click(object sender, RoutedEventArgs e) => ink.Close();
}

using System.Windows;
using System.Windows.Controls;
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
        foreach (var (button, tool) in NumberedButtons()) HookDrag(button, tool);
        ArrangeTools();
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
        };
    }

    /// <summary>The five color dots under the bar, in the colors in use (the user's own, from the settings).</summary>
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

    private RectI screenRect;

    /// <summary>
    /// Shows the toolbar at the top middle of the screen the first time (left middle as a column), or where it was last
    /// left when the user asked for that; where the user put it after that while this layer is open.
    /// </summary>
    public void ShowOn(System.Drawing.Rectangle screen, double scale)
    {
        if (Owner == null && ink.IsVisible) Owner = ink;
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
    }

    private void ApplyFold()
    {
        bool folded = ink.Host.Settings.InkBarCollapsed;
        CollapseGlyph.Icon = folded ? "Expand" : "Collapse";
        CollapseButton.ToolTip = folded ? "Open the bar" : "Fold the bar";
        foreach (var child in Tools.Children.OfType<FrameworkElement>())
            if (child != Grip && child != CollapseButton && child != Numbered)
                child.Visibility = folded ? Visibility.Collapsed : Visibility.Visible;
        foreach (var (button, tool) in NumberedButtons())
            button.Visibility = !folded || tool == ink.Tool ? Visibility.Visible : Visibility.Collapsed;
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
        On(NoteButton, ink.Tool == InkTool.Note);
        On(TextButton, ink.Tool == InkTool.Text);
        // Frames and balloons have a color of their own (C); the ink tools share the pen's.
        bool notes = ink.Tool is InkTool.Frame or InkTool.Balloon;
        int lit = notes ? ink.TextTone - 1 : ink.ColorIndex;
        for (int i = 0; i < swatches.Count; i++) swatches[i].Stroke = i == lit ? Theme.Cream : Theme.Quiet;
        // Colors (and the line size, for what draws a line) open in the panel under the bar, so the bar never changes length.
        PenPanel.Visibility = ink.Tool is InkTool.Pen or InkTool.Highlighter or InkTool.Arrow or InkTool.Frame or InkTool.Balloon or InkTool.Text ? Visibility.Visible : Visibility.Collapsed;
        SizeButton.Visibility = SizeDivider.Visibility = notes || ink.Tool == InkTool.Text ? Visibility.Collapsed : Visibility.Visible;
        SizeGlyph.Icon = $"Size{ink.PenSize}";
        SizeButton.ToolTip = $"Line: {ScreenInk.SizeNames[ink.PenSize].ToLowerInvariant()} ({ink.KeyOf(InkAction.LineSize)})";
        On(ModeButton, ink.IsFrozen);
        ModeButton.ToolTip = ink.IsFrozen ? $"Back to live ({ink.KeyOf(InkAction.Freeze)})" : $"Freeze ({ink.KeyOf(InkAction.Freeze)})";
        On(AppsButton, ink.PassThrough);
        AppsButton.IsEnabled = !ink.IsFrozen;
        // Drawing again has no key of its own: the layer is hidden then, and the way back is the global shortcut.
        AppsButton.ToolTip = ink.IsFrozen ? $"Use apps ({ink.KeyOf(InkAction.UseApps)}): only while live" : ink.PassThrough ? "Draw again (the shortcut)" : $"Use apps ({ink.KeyOf(InkAction.UseApps)}, or hold Ctrl)";
        ApplyFold();
    }

    // ---------- The numbered tools: their order, keys and dragging ----------

    private IEnumerable<(Button Button, InkTool Tool)> NumberedButtons() => new[]
    {
        (FrameButton, InkTool.Frame), (BalloonButton, InkTool.Balloon), (ArrowButton, InkTool.Arrow),
        (NoteButton, InkTool.Note), (PenButton, InkTool.Pen), (HighlighterButton, InkTool.Highlighter), (TextButton, InkTool.Text),
    };

    private Button ButtonOf(InkTool tool) => NumberedButtons().First(b => b.Tool == tool).Button;

    /// <summary>Puts the numbered tools in the saved order and writes each one's number in its tooltip.</summary>
    public void ArrangeTools()
    {
        var order = ink.ToolOrder;
        Numbered.Children.Clear();
        foreach (var tool in order) Numbered.Children.Add(ButtonOf(tool));
        foreach (var (button, tool) in NumberedButtons())
        {
            string letter = tool switch
            {
                InkTool.Pen => $" or {ink.KeyOf(InkAction.Pen)}", InkTool.Highlighter => $" or {ink.KeyOf(InkAction.Highlighter)}",
                InkTool.Balloon => $" or {ink.KeyOf(InkAction.Balloon)}", InkTool.Arrow => $" or {ink.KeyOf(InkAction.Arrow)}",
                InkTool.Note => $" or {ink.KeyOf(InkAction.Note)}", InkTool.Text => $" or {ink.KeyOf(InkAction.Text)}", _ => "",
            };
            button.ToolTip = $"{ToolOrder.Name(tool)} ({ToolOrder.NumberOf(order, tool)}{letter}) · drag to change its number";
        }
        SelectButton.ToolTip = $"Copy an area ({ink.KeyOf(InkAction.Select)})";
        PickButton.ToolTip = $"Pick a color ({ink.KeyOf(InkAction.Pick)})";
        Grip.ToolTip = $"Move (drag) · Double-click: turn the bar ({ink.KeyOf(InkAction.Turn)})";
    }

    private Button? dragged;
    private Point dragFrom;
    private bool reordering;

    private void HookDrag(Button button, InkTool tool)
    {
        button.PreviewMouseLeftButtonDown += (_, e) =>
        {
            dragged = button;
            dragFrom = e.GetPosition(Numbered);
            reordering = false;
        };
        button.PreviewMouseMove += (_, e) =>
        {
            if (dragged != button || e.LeftButton != MouseButtonState.Pressed) return;
            var at = e.GetPosition(Numbered);
            if (!reordering && (at - dragFrom).Length < 6) return;
            if (!reordering)
            {
                reordering = true;
                button.CaptureMouse();
                button.Opacity = 0.6;
            }
            // The slot under the pointer, along the row (or the column when the bar stands up).
            double along = Vertical ? at.Y : at.X, size = Vertical ? button.ActualHeight : button.ActualWidth;
            int to = Math.Clamp((int)(along / Math.Max(1, size)), 0, Numbered.Children.Count - 1);
            int from = Numbered.Children.IndexOf(button);
            if (to == from) return;
            Numbered.Children.RemoveAt(from);
            Numbered.Children.Insert(to, button);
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
            var order = Numbered.Children.OfType<Button>().Select(b => NumberedButtons().First(n => n.Button == b).Tool).ToArray();
            ink.SetToolOrder(order);
            SetStatus($"{ToolOrder.Name(tool)} is now {ToolOrder.NumberOf(order, tool)}");
        };
    }

    private static void On(Button button, bool on)
    {
        button.Background = on ? Theme.ActiveFill : Brushes.Transparent;
        button.Foreground = on ? Theme.Ember : Theme.Cream;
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
        if (e.ClickCount == 2) ink.ToggleVertical();
        else
        {
            GetWindowRect(new WindowInteropHelper(this).Handle, out var before);
            DragMove(); // returns when the button is let go
            GetWindowRect(new WindowInteropHelper(this).Handle, out var after);
            if (after.Left != before.Left || after.Top != before.Top) Dropped();
        }
    }

    // ---------- Right-click menu: every tool with its key, so the menu also teaches the keys ----------

    private void Bar_ContextMenuOpening(object sender, ContextMenuEventArgs e)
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
        foreach (var t in order.Where(t => t is not (InkTool.Pen or InkTool.Highlighter)))
            Item(ToolOrder.Name(t), $"{ToolOrder.NumberOf(order, t)}", () => ink.SetTool(t), ink.Tool == t);
        Line();
        Item("Copy an area", ink.KeyOf(InkAction.Select), () => ink.SetTool(InkTool.Select), ink.Tool == InkTool.Select);
        Item("Pick a color", ink.KeyOf(InkAction.Pick), () => ink.SetTool(InkTool.Pick), ink.Tool == InkTool.Pick);
        Item(ink.IsFrozen ? "Back to live" : "Freeze the screen", ink.KeyOf(InkAction.Freeze), () => ink.SetFrozen(!ink.IsFrozen), ink.IsFrozen);
        Item("Use apps", ink.KeyOf(InkAction.UseApps), () => ink.SetPassThrough(true)).IsEnabled = !ink.IsFrozen;
        Line();
        Item("Highlighter", $"{ink.KeyOf(InkAction.Highlighter)} or {ToolOrder.NumberOf(order, InkTool.Highlighter)}", () => ink.SetTool(InkTool.Highlighter), ink.Tool == InkTool.Highlighter);
        Item("Pen", $"{ink.KeyOf(InkAction.Pen)} or {ToolOrder.NumberOf(order, InkTool.Pen)}", () => ink.SetTool(InkTool.Pen), ink.Tool == InkTool.Pen);
        Item($"Line: {ScreenInk.SizeNames[ink.PenSize].ToLowerInvariant()}", ink.KeyOf(InkAction.LineSize), () => ink.SetPenSize(ScreenInk.NextSize(ink.PenSize)));
        Item("Next color", "Shift+1 to 5", () => ink.SetColor((ink.ColorIndex + 1) % ScreenInk.Colors.Length));
        Line();
        Item(Vertical ? "Bar at the top" : "Bar on the left", ink.KeyOf(InkAction.Turn), ink.ToggleVertical);
        Item("Save as PNG", "Ctrl+S", () => ink.CopyAndClose(null, save: true));
        Item("Copy all and close", "Ctrl+C / Ctrl+Enter", () => ink.CopyAndClose(null));
        Line();
        Item(ink.Host.Settings.InkBarCollapsed ? "Open the bar" : "Fold the bar", "", () => Collapse_Click(this, new RoutedEventArgs()));
        Item("Settings", "", () => InkSettingsWindow.ShowOnce(ink, ink.Host));
        Item("How it works", "", () => HelpWindow.ShowOnce(this));
        Bar.ContextMenu = menu;
    }

    public bool Vertical { get; private set; }

    /// <summary>Lays the tools out in a row or a column. The pen panel and the status pill stay under the tools either way, as a row.</summary>
    public void SetVertical(bool vertical)
    {
        Vertical = vertical;
        var o = vertical ? Orientation.Vertical : Orientation.Horizontal;
        Tools.Orientation = o;
        Numbered.Orientation = o;
        Grip.Width = vertical ? double.NaN : 22;
        Grip.Height = vertical ? 22 : double.NaN;
        Grip.LayoutTransform = vertical ? new RotateTransform(90) : Transform.Identity;
        foreach (var child in Tools.Children.OfType<FrameworkElement>())
        {
            if (child is Rectangle r)
            {
                r.Width = vertical ? double.NaN : 1;
                r.Height = vertical ? 1 : double.NaN;
                r.Margin = vertical ? new Thickness(11, 10, 11, 10) : new Thickness(10, 11, 10, 11);
            }
            else if (child is Button b) b.Margin = vertical && b.Margin.Left > 0 ? new Thickness(0, 2, 0, 0) : !vertical && b.Margin.Top > 0 ? new Thickness(2, 0, 0, 0) : b.Margin;
        }
        placed = false; // place it again: top middle for a row, left middle for a column
    }
    private void Pen_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Pen);
    private void Highlighter_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Highlighter);
    private void Select_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Select);
    private void Balloon_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Balloon);
    private void Arrow_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Arrow);
    private void Note_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Note);
    private void Text_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Text);
    private void Frame_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Frame);
    private void Pick_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Pick);
    private void CopyAll_Click(object sender, RoutedEventArgs e) => ink.CopyAndClose(null);
    private void Undo_Click(object sender, RoutedEventArgs e) => ink.Undo();
    private void Clear_Click(object sender, RoutedEventArgs e) => ink.ClearInk();
    private void Mode_Click(object sender, RoutedEventArgs e) => ink.SetFrozen(!ink.IsFrozen);
    private void Apps_Click(object sender, RoutedEventArgs e) => ink.SetPassThrough(!ink.PassThrough);
    private void Size_Click(object sender, RoutedEventArgs e) => ink.SetPenSize(ScreenInk.NextSize(ink.PenSize));
    private void Save_Click(object sender, RoutedEventArgs e) => ink.CopyAndClose(null, save: true);
    private void Close_Click(object sender, RoutedEventArgs e) => ink.Close();
}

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
        for (int i = 0; i < ScreenInk.Colors.Length; i++)
        {
            int index = i;
            var dot = new Ellipse { Width = 16, Height = 16, StrokeThickness = 2, Fill = (Brush)new BrushConverter().ConvertFromString(ScreenInk.Colors[i])! };
            var button = new Button { Style = (Style)Resources["InkButton"], Content = dot, Width = 28, ToolTip = $"{InkText.ToneName(i + 1)} (Shift+{i + 1})" };
            button.Click += (_, _) => ink.SetColor(index);
            swatches.Add(dot);
            Swatches.Children.Add(button);
        }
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

    /// <summary>Shows the toolbar at the top middle of the screen the first time, where the user left it after that.</summary>
    public void ShowOn(System.Drawing.Rectangle screen, double scale)
    {
        if (Owner == null && ink.IsVisible) Owner = ink;
        Show();
        if (placed) return;
        placed = true;
        UpdateLayout();
        var hwnd = new WindowInteropHelper(this).Handle;
        GetWindowRect(hwnd, out var r);
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        int x = Vertical ? screen.X + (int)(4 * scale) : screen.X + (screen.Width - w) / 2;
        int y = Vertical ? screen.Y + (screen.Height - h) / 2 : screen.Y + (int)(4 * scale);
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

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
        for (int i = 0; i < swatches.Count; i++)
            swatches[i].Stroke = i == ink.ColorIndex && ink.Tool is InkTool.Pen or InkTool.Highlighter or InkTool.Arrow or InkTool.Note ? Theme.Cream : Theme.Quiet;
        // Colors and size belong to the free-hand tools: only those show them, so the bar stays short.
        PenOptions.Visibility = ink.Tool is InkTool.Pen or InkTool.Highlighter ? Visibility.Visible : Visibility.Collapsed;
        SizeGlyph.Icon = $"Size{ink.PenSize}";
        SizeButton.ToolTip = $"Line: {ScreenInk.SizeNames[ink.PenSize].ToLowerInvariant()} (W)";
        On(ModeButton, ink.IsFrozen);
        ModeButton.ToolTip = ink.IsFrozen ? "Back to live (F)" : "Freeze (F)";
        On(AppsButton, ink.PassThrough);
        AppsButton.IsEnabled = !ink.IsFrozen;
        // Drawing again has no key of its own: the layer is hidden then, and the way back is the global shortcut.
        AppsButton.ToolTip = ink.IsFrozen ? "Use apps (U): only while live" : ink.PassThrough ? "Draw again (the shortcut)" : "Use apps (U)";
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
        else DragMove();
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

        Item("Frame", "1", () => ink.SetTool(InkTool.Frame), ink.Tool == InkTool.Frame);
        Item("Speech bubble", "2", () => ink.SetTool(InkTool.Balloon), ink.Tool == InkTool.Balloon);
        Item("Arrow", "3", () => ink.SetTool(InkTool.Arrow), ink.Tool == InkTool.Arrow);
        Item("Sticky note", "4", () => ink.SetTool(InkTool.Note), ink.Tool == InkTool.Note);
        Line();
        Item("Copy an area", "S", () => ink.SetTool(InkTool.Select), ink.Tool == InkTool.Select);
        Item("Pick a color", "I", () => ink.SetTool(InkTool.Pick), ink.Tool == InkTool.Pick);
        Item(ink.IsFrozen ? "Back to live" : "Freeze the screen", "F", () => ink.SetFrozen(!ink.IsFrozen), ink.IsFrozen);
        Item("Use apps", "U", () => ink.SetPassThrough(true)).IsEnabled = !ink.IsFrozen;
        Line();
        Item("Highlighter", "H", () => ink.SetTool(InkTool.Highlighter), ink.Tool == InkTool.Highlighter);
        Item("Pen", "P", () => ink.SetTool(InkTool.Pen), ink.Tool == InkTool.Pen);
        Item($"Line: {ScreenInk.SizeNames[ink.PenSize].ToLowerInvariant()}", "W", () => ink.SetPenSize(ScreenInk.NextSize(ink.PenSize)));
        Item("Next pen color", "Shift+1 to 5", () => ink.SetColor((ink.ColorIndex + 1) % ScreenInk.Colors.Length));
        Line();
        Item(Vertical ? "Bar at the top" : "Bar on the left", "V", ink.ToggleVertical);
        Item("Save as PNG", "Ctrl+S", () => ink.CopyAndClose(null, save: true));
        Item("Copy all and close", "Ctrl+C", () => ink.CopyAndClose(null));
        Line();
        Item("How it works", "", () => HelpWindow.ShowOnce(this));
        Bar.ContextMenu = menu;
    }

    public bool Vertical { get; private set; }

    /// <summary>Lays the tools out in a row or a column. The status pill stays under the tools either way.</summary>
    public void SetVertical(bool vertical)
    {
        Vertical = vertical;
        var o = vertical ? Orientation.Vertical : Orientation.Horizontal;
        Tools.Orientation = PenOptions.Orientation = Swatches.Orientation = o;
        Grip.Width = vertical ? double.NaN : 22;
        Grip.Height = vertical ? 22 : double.NaN;
        Grip.LayoutTransform = vertical ? new RotateTransform(90) : Transform.Identity;
        foreach (var child in Tools.Children.OfType<FrameworkElement>().Concat(PenOptions.Children.OfType<FrameworkElement>()))
        {
            if (child is Rectangle r)
            {
                r.Width = vertical ? double.NaN : 1;
                r.Height = vertical ? 1 : double.NaN;
                r.Margin = vertical ? new Thickness(11, 10, 11, 10) : new Thickness(10, 11, 10, 11);
            }
            else if (child is Button b) b.Margin = vertical && b.Margin.Left > 0 ? new Thickness(0, 2, 0, 0) : !vertical && b.Margin.Top > 0 ? new Thickness(2, 0, 0, 0) : b.Margin;
        }
        foreach (Button sw in Swatches.Children) sw.Height = vertical ? 28 : 36;
        foreach (Button sw in Swatches.Children) sw.Width = vertical ? 36 : 28;
        Swatches.Margin = vertical ? new Thickness(0, 2, 0, 0) : new Thickness(2, 0, 0, 0);
        placed = false; // place it again: top middle for a row, left middle for a column
    }
    private void Pen_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Pen);
    private void Highlighter_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Highlighter);
    private void Select_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Select);
    private void Balloon_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Balloon);
    private void Arrow_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Arrow);
    private void Note_Click(object sender, RoutedEventArgs e) => ink.SetTool(InkTool.Note);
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

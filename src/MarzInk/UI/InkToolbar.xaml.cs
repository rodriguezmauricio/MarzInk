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
    private static readonly Brush Active = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF));
    private static readonly Brush Quiet = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF));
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
            var button = new Button { Style = (Style)Resources["InkButton"], Content = dot, Width = 26, ToolTip = $"{InkText.ToneName(i + 1)} (Shift+{i + 1})" };
            button.Click += (_, _) => ink.SetColor(index);
            swatches.Add(dot);
            Swatches.Children.Add(button);
        }
        ToolTipService.SetShowOnDisabled(AppsButton, true);
        statusTimer.Tick += (_, _) =>
        {
            statusTimer.Stop();
            StatusText.Visibility = Visibility.Collapsed;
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
        var hwnd = new WindowInteropHelper(this).Handle;
        GetWindowRect(hwnd, out var r);
        SetWindowPos(hwnd, IntPtr.Zero, screen.X + (screen.Width - (r.Right - r.Left)) / 2, screen.Y + (int)(4 * scale), 0, 0,
            SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    /// <summary>Redraws which tool, color and mode are on.</summary>
    public void Refresh()
    {
        PenButton.Background = ink.Tool == InkTool.Pen ? Active : Brushes.Transparent;
        HighlighterButton.Background = ink.Tool == InkTool.Highlighter ? Active : Brushes.Transparent;
        SelectButton.Background = ink.Tool == InkTool.Select ? Active : Brushes.Transparent;
        BalloonButton.Background = ink.Tool == InkTool.Balloon ? Active : Brushes.Transparent;
        FrameButton.Background = ink.Tool == InkTool.Frame ? Active : Brushes.Transparent;
        PickButton.Background = ink.Tool == InkTool.Pick ? Active : Brushes.Transparent;
        ArrowButton.Background = ink.Tool == InkTool.Arrow ? Active : Brushes.Transparent;
        NoteButton.Background = ink.Tool == InkTool.Note ? Active : Brushes.Transparent;
        for (int i = 0; i < swatches.Count; i++)
            swatches[i].Stroke = i == ink.ColorIndex && ink.Tool is InkTool.Pen or InkTool.Highlighter or InkTool.Arrow or InkTool.Note ? Brushes.White : Quiet;
        ModeButton.Background = ink.IsFrozen ? Active : Brushes.Transparent;
        ModeButton.ToolTip = ink.IsFrozen ? "Back to live (F)" : "Freeze (F)";
        AppsButton.Background = ink.PassThrough ? Active : Brushes.Transparent;
        AppsButton.IsEnabled = !ink.IsFrozen;
        // Drawing again has no key of its own: the layer is hidden then, and the way back is the global shortcut.
        AppsButton.ToolTip = ink.IsFrozen ? "Use apps (U): only while live" : ink.PassThrough ? "Draw again (the shortcut)" : "Use apps (U)";
    }

    /// <summary>A short message under the tools, gone after a moment.</summary>
    public void SetStatus(string text)
    {
        StatusText.Text = text;
        StatusText.Visibility = Visibility.Visible;
        statusTimer.Stop();
        statusTimer.Start();
    }

    /// <summary>For the self-test: the tools row's width and height (WPF units), and every word that shows on the toolbar.</summary>
    internal Size ToolsSize => new(Tools.ActualWidth, Tools.ActualHeight);

    internal Size PanelSize => new(ActualWidth - 32, ActualHeight - 32);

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

    private void Grip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();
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
    private void Close_Click(object sender, RoutedEventArgs e) => ink.Close();
}
